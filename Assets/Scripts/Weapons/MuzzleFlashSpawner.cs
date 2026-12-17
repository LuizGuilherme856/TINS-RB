///Similar to CapsuleSpawner; consider sharing common behavior.
using MoreMountains.Feedbacks;
using System.Collections.Generic;
using UnityEngine;

public class MuzzleFlashSpawner : MonoBehaviour
{
    [SerializeField] private ShootingHandler shootingHandler;
    [SerializeField] private Aim aim;
    [SerializeField] private PlayerInputHandler playerInputHandler;
    [SerializeField] private List<MMMiniObjectPooler> poolers;

    private MMMiniObjectPooler currentPool;
    private GunData gunData;
    private Vector3 originalScale;

    private void Awake()
    {
        originalScale = transform.localScale;
        var poolers = GetComponents<MMMiniObjectPooler>();
        this.poolers.AddRange(poolers);
        
    }

    private void OnEnable()
    {
        shootingHandler.OnShoot += InstantiateMuzzleFlash;
    }

    private void OnDisable()
    {
        if (shootingHandler) shootingHandler.OnShoot -= InstantiateMuzzleFlash;
    }

    private void UpdatePool()
    {
        currentPool = null;
        if (!gunData.hasMuzzleFlash || !gunData.muzzleFlash) return;
        foreach (var pool in poolers)
        {
            if (!pool || pool.GameObjectToPool != gunData.muzzleFlash) continue;
            currentPool = pool;
            break;
        }
    }

    private void InstantiateMuzzleFlash()
    {
        if (!currentPool) return;
        var flash = currentPool.GetPooledGameObject();
        if (!flash) return;
        flash.transform.SetPositionAndRotation(shootingHandler.MuzzlePosition, aim.transform.rotation);
        flash.transform.localScale = new Vector3(aim.GetIsAimingRight() ? originalScale.x : -originalScale.x,
            originalScale.y, 1f);
        flash.SetActive(true);
    }

    public void UpdateBulletData(GunData gunData)
    {
        this.gunData = gunData;
        UpdatePool();
    }
}
