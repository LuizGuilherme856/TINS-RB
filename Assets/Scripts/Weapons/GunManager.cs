using TINS.Campaign;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using MoreMountains.Feedbacks;
using Random = UnityEngine.Random;

/// <summary>
/// Controls gun firing and reloading, delegating
/// projectile creation to ShootingHandler.
/// </summary>
// Coordinates trigger state, ammunition, and reload lifecycle; ShootingHandler owns projectile pools.
// A weapon switch must cancel the old reload coroutine before starting work on another weapon.
public class GunManager : MonoBehaviour
{
    #region Properties
    [field: SerializeField] public GunData gunData { get; private set; }
    [SerializeField] private PlayerInputHandler playerInput;
    [SerializeField] private Transform firePoint;
    [SerializeField] private Transform gunTransform;
    [SerializeField] private Health playerHealth;
    [SerializeField] private PlayerData playerData;
    [SerializeField] private StatsCalculator statsCalculator;

    [SerializeField] private RuneInventory runeUpgradeManager;
    [SerializeField] private MMF_Player noAmmoFeedbacks, changeWeaponFeedbacks, ammoNotConsumedFeedbacks;
    [SerializeField] private bool infiniteAmmo = false,
        
        playerClone = false; //Whether this manager belongs to an ability-created player clone.

    public event Action OnWeaponChange;
   // public event Action OnStopShooting;

    public event Action OnStartReloading, OnCancelReloading, OnFinishReload, OnReloadWithEmptyMagazine;

    private Aim aim;
    private GunInventory inventory;
    private GunData standaloneGun;
    private GunAmmo standaloneAmmo;

    public GunAmmo Ammo
    {
        get
        {
            if (gunData == null) return null;
            if (inventory != null) return inventory.GetAmmo(gunData);
            if (standaloneGun != gunData)
            {
                standaloneGun = gunData;
                standaloneAmmo = new GunAmmo();
                standaloneAmmo.Reset(gunData);
            }
            return standaloneAmmo;
        }
    }
    private bool infiniteReserveAmmo => !playerClone && TINS.Campaign.CampaignCombatRules.IsCampaignMission;
    private bool FreeMagazine => CampaignDev.UnlimitedAmmo && infiniteReserveAmmo;
    private bool isShootButtonHeldDown = false, isReloading = false;
    private float currentFireRateTimer = 0;
    private float currentBurstRate = 0;
    private int burstSize;
    private bool shootBurst = false;
    private HoveringShotManager hoveringShotManager;
    private Coroutine reloadCoroutine_TechBooh;

    //cached components
    private bool CampaignFireBlocked => infiniteReserveAmmo && CampaignJourneyPopup.IsOpen;
    private bool CampaignReloading => infiniteReserveAmmo && isReloading;
    private bool FiresWhileHeld => gunData.gunType == GunType.automatic || gunData.gunType == GunType.hoveringShot;
    private ShootingHandler shootingHandler;
    private RaycastShootingHandler raycastShootingHandler;
    private SpriteRenderer spriteRenderer;
    private HandleGunSFX handleGunSFX;

    
    //[Header("DEBUG")]
    //[SerializeField] private bool showDebug = true;

    #endregion

    private void Awake()
    {
        // The campaign player keeps an inexhaustible reserve, but still empties and reloads each magazine.
        if (infiniteReserveAmmo) infiniteAmmo = false;

        inventory = GetComponentInParent<GunInventory>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        shootingHandler = GetComponent<ShootingHandler>();
        handleGunSFX = GetComponent<HandleGunSFX>();
        raycastShootingHandler = GetComponent<RaycastShootingHandler>();
        hoveringShotManager = GetComponentInChildren<HoveringShotManager>();
        aim = GetComponentInParent<Aim>();
    }

    private void OnEnable()
    {
        playerInput.OnShootButtonDown += TriggerShooting;
        playerInput.OnReload += TryManualReload;
        playerInput.OnShootButtonUp += StopShooting;

        
    }

    private void OnDisable()
    {
        playerInput.OnShootButtonDown -= TriggerShooting;
        playerInput.OnReload -= TryManualReload;
        playerInput.OnShootButtonUp -= StopShooting;
        CancelReload_TechBooh(false);
        isShootButtonHeldDown = false;
        shootBurst = false;
    }

    private void Start()
    {
        if (gunData == null)
        {
            Debug.Log("Arma nula no gun manager");
            return;
        }
        Refresh();
    }

     
    private void Update()
    {
        if (FreeMagazine && gunData != null)
        {
            if (isReloading) CancelReload_TechBooh();
            int full = gunData.GetMaxAmmoOnClip();
            if (Ammo.Rounds < full) Ammo.SetRounds(full);
        }
        if (CampaignFireBlocked)
        {
            if (isShootButtonHeldDown || shootBurst) StopShooting();
            currentFireRateTimer -= Time.deltaTime;
            return;
        }
        ShootContinuously();
        ShootBurst();
    }

    private void ShootBurst()
    {
        if (gunData == null || CampaignReloading) return;
        if (gunData.gunType != GunType.burst) return;

        if (shootBurst && burstSize >1 && currentBurstRate <= 0)
        {
            TryToShoot();
            burstSize--;
            currentBurstRate = gunData.burstRate;

            if (burstSize <= 0) StopShooting();
        }
        currentBurstRate -= Time.deltaTime;
        
    }

    private void TriggerShooting()
    {
        if (CampaignFireBlocked || gunData == null) return;

        if(playerClone == false)
            if (playerHealth.GetCurrentHealth() <= 0) return; //The player is dead.

        if (CampaignReloading)
        {
            if (FiresWhileHeld) isShootButtonHeldDown = true;
            return;
        }

        isShootButtonHeldDown = true;

        if (currentFireRateTimer <= 0)
        {
            if (gunData.gunType == GunType.burst)
            {
                shootBurst = true;
                burstSize = gunData.burstSize;
            }

            TryToShoot();
        }

        //Clamp ammunition after reload to prevent exceeding capacity.
        if (Ammo.Rounds > gunData.GetMaxAmmoOnClip()) Ammo.SetRounds( gunData.GetMaxAmmoOnClip());

    }

    private void TryToShoot()
    {
        if (CampaignReloading) return;
        //At least one magazine round is required. If a shot costs more than remains,
        //take the remainder from reserves: a three-round shot with two in the magazine
        //consumes two magazine rounds and one reserve round.
        bool freeShot = infiniteAmmo || FreeMagazine;
        if (Ammo.Rounds >= 1 || freeShot)
        {
            CancelReload_TechBooh();

            if (gunData.gunType == GunType.hoveringShot) hoveringShotManager.StartShooting();
            // Input callbacks can fire before Aim.Update, especially on a fast direction change.
            float angle = playerInput.GetAimAngle();
            aim.ApplyAngle(angle);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            if (infiniteReserveAmmo) SimulationRecorder.Live?.Shot(gunData, transform.position);
#endif
            shootingHandler.InstantiateShot(firePoint.position, angle, Ammo.Rounds);
            if(infiniteReserveAmmo)CampaignMissionRuntime.Active?.RegisterShot(this);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            if (SimulationRecorder.Live != null) SimulationRecorder.Live.currentShot = 0;
#endif

            //Consume ammunition only when this weapon manager is not using infinite ammo.
            if (!freeShot)
            {
                float randomNumber = Random.Range(0.0f, 1.0f);
                if(randomNumber<= statsCalculator.CalculateChanceOfNotConsumingAmmo(gunData.chanceOfNotConsumingAmmo))
                {
                    ammoNotConsumedFeedbacks.PlayFeedbacks();
                }
                else
                {
                    int spent = infiniteReserveAmmo
                        ? CampaignCombatRules.RoundsPerShot(gunData)
                        : gunData.GetAmmoConsumedPerShot();
                    Ammo.Spend(spent, !infiniteReserveAmmo);
                }
            }

            currentFireRateTimer = gunData.fireRate * (infiniteReserveAmmo ? CampaignMissionRuntime.Active?.FireInterval ?? 1f : 1f);

            //Reload automatically when the magazine is empty.
            if (!freeShot && Ammo.Rounds < 1 && (Ammo.Reserve > 0 || infiniteReserveAmmo))
            {
                TriggerReload();
            }

            //Aux.Print(Ammo.Rounds.ToString(), showDebug);
        }
        else if (Ammo.Reserve > 0 || infiniteReserveAmmo)
        {
            TriggerReload();
        }
        else //No ammunition; play the dry-fire sound.
        {
            noAmmoFeedbacks.PlayFeedbacks();
        }
    }

    private void ShootContinuously()
    {
        if (gunData == null) return;

        if (isShootButtonHeldDown && currentFireRateTimer <= 0 && FiresWhileHeld && !CampaignReloading)
        {
            TriggerShooting();
            currentFireRateTimer = gunData.fireRate * (infiniteReserveAmmo ? CampaignMissionRuntime.Active?.FireInterval ?? 1f : 1f);
        }
        currentFireRateTimer -= Time.deltaTime;
    }

    public void StopShooting()
    {
        if (gunData == null) return;

        if (playerClone == false)
        {
            hoveringShotManager?.StopShooting();
            if(gunData.gunType == GunType.hoveringShot) handleGunSFX.StopContinuousShootingSfx();
            
        }

        isShootButtonHeldDown = false;
        shootBurst = false;
        burstSize = gunData.burstSize;
    }

    private void TryManualReload()
    {
        if (gunData == null) return;

        if (isShootButtonHeldDown || shootBurst)
        {
            return;
        }

        TriggerReload();
    }

    private void TriggerReload()
    {
        if (gunData == null || FreeMagazine) return;

        if (isReloading == false && Ammo.Rounds < gunData.GetMaxAmmoOnClip())
        {
            if(Ammo.Reserve > 0 || infiniteReserveAmmo)
            {
                // TechBooh:
                // Stop an existing reload coroutine before starting another.
                // Ordering matters: cancellation after marking
                // isReloading = true would invalidate the new reload and prevent completion.
                CancelReload_TechBooh(false);

                OnStartReloading?.Invoke();

                if (Ammo.Rounds == 0)
                {
                    OnReloadWithEmptyMagazine?.Invoke();
                }

                isReloading = true;
                hoveringShotManager?.StopShooting();
                float reloadTime = statsCalculator.CalculateNewReloadTime(gunData.reloadTime);
                reloadCoroutine_TechBooh = StartCoroutine(Reload(reloadTime, gunData, Ammo));
            }
        }
    }

    private IEnumerator Reload(float timer, GunData weapon, GunAmmo ammo)
    {
        yield return new WaitForSeconds(timer);
        if (!isReloading || gunData != weapon || Ammo != ammo) yield break;

        isReloading = false;
        reloadCoroutine_TechBooh = null;
        int room = Mathf.Max(0, weapon.GetMaxAmmoOnClip() - ammo.Rounds);
        int loaded = infiniteReserveAmmo ? room : Mathf.Min(room, ammo.Reserve);
        ammo.Reload(ammo.Rounds + loaded, infiniteReserveAmmo ? 0 : loaded);
        OnFinishReload?.Invoke();
    }

    public void ChangeGun(GunData gunData)
    {
        if (gunData == null) return;
        if (gunData.gunType == GunType.hoveringShot) hoveringShotManager.UpdateHoveringShot(gunData);
        if(this.gunData != null &&  this.gunData.gunType == GunType.hoveringShot)
        {
            hoveringShotManager?.StopShooting();
            handleGunSFX.StopContinuousShootingSfx();
        }

        if (this.gunData != gunData) changeWeaponFeedbacks.PlayFeedbacks(); //Do not replay the sound when switching to the same weapon.
        this.gunData = gunData;
        Refresh();
        CancelReload_TechBooh();

    }

    /// <summary>
    /// TechBooh:
    /// Actually stop the previous reload coroutine.
    /// Previously, only isReloading changed; the old coroutine remained active
    /// and could finish the next reload early using the previous elapsed time.
    /// </summary>
    private void CancelReload_TechBooh(bool triggerEvent = true)
    {
        isReloading = false;

        if (reloadCoroutine_TechBooh != null)
        {
            StopCoroutine(reloadCoroutine_TechBooh);
            reloadCoroutine_TechBooh = null;
        }

        if (triggerEvent)
        {
            OnCancelReloading?.Invoke();
        }
    }

    private void Refresh()
    {
        if (gunData == null) return;
        // Apply defaults before OnWeaponChange lets the campaign hands align the barrel.
        gunTransform.localPosition = gunData.posOffset;
        firePoint.localPosition = gunData.firePointOffset;
        spriteRenderer.sprite = gunData.sprite;
        shootingHandler.UpdateBulletData(aim, gunData);
        burstSize = gunData.burstSize;
        //raycastShootingHandler.UpdateBulletData(aim, gunData);
        handleGunSFX.SetGunData(gunData);
        OnWeaponChange?.Invoke();
        //maxAmmo = gunData.maxAmmo;
    }

    internal void SetMuzzlePosition(Vector3 position) => firePoint.position = position;

    public bool IsShooting()
    {
        if(isShootButtonHeldDown && !CampaignReloading && Ammo?.Rounds > 0)
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    public void PlayerHasNoGun()
    {
        SetEquipedGun(null);
        spriteRenderer.sprite = null;
    }

    public void SetEquipedGun( GunData gunData)
    {
        this.gunData = gunData;
        Refresh();
    }

    public GunData GetEquipedGun()
    {
        return gunData;
    }
}
