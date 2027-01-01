using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using TINS.Campaign;


public class PlayerInputHandler : MonoBehaviour
{
    private PlayerMovement playerMovement;
    private Health health;
    [SerializeField] private Camera mainCamera;
    private PlayerInput playerInput;
    private Vector2 oldJoystickAim, newJoystickAim, movementInput;

    [SerializeField] private bool isOnMenu = false, //Menus skip gameplay-component lookups.
         showDebug = true, playerClone = false; //The clone is summoned by the rabbit character's ability.

    [SerializeField] bool disableMouseAndKeyboard = false;


    [SerializeField] private bool forceReadKey = false; //Bypass normal input restrictions for explicit scripted flows.
    //Used to skip the introduction video.

    public event Action OnShootButtonDown, OnShootButtonUp, OnMeleeButtonDown, OnMeleeButtonUp,
          OnReload, OnSpecialAttackButtonDown, OnMiddleMouseButtonUp, OnDash;
    public event Action OnMouseScrollUp, OnMouseScrollDown;
    public event Action OnKey1, OnKey2, OnKey3, OnKey4;
    public event Action OnInteract;
    public bool IsInteractHeld { get; private set; }
    private bool skillCheckMovementLocked;

    public event Action OnEscape, OnInventory, OnCheat;
    public event Action OnLeftShoulderDown, OnRightShoulderDown;
    public event Action OnLeftShoulderUp, OnRightShoulderUp;
    public event Action OnMenuB, OnMenuY;


    public event Action OnControllerChange;

    private float changeGunDelay = 0.5f;//Throttle weapon switching.
    private float changeGunDelayTimer;

    // TechBooh: serialize this state so recompiling in Play Mode
    // does not temporarily change A prompts back to E.
    [field: SerializeField] public bool isUsingController { get; private set; }

    // TechBooh: retain the controller family so the UI
    // can automatically choose Xbox, PlayStation, or Nintendo Switch glyphs.
    [field: SerializeField] public InputPromptDeviceType CurrentPromptDevice { get; private set; }

    private InputAction flashAction;
    internal bool UsesSeatInput { get; private set; }
    private bool seatFiring;
    private float seatAngle;
    internal void SyncSeatAngle(float angle) => seatAngle = angle;

    internal void SetSeatDevice(InputPromptDeviceType device)
    {
        if (CurrentPromptDevice == device) return;
        CurrentPromptDevice = device;
        isUsingController = device != InputPromptDeviceType.KeyboardMouse;
        OnControllerChange?.Invoke();
    }

    internal void UseSeatInput(bool controller)
    {
        UsesSeatInput = true;
        if (flashAction != null) flashAction.performed -= ReadFlashInput;
        var original = GetComponent<PlayerInput>();
        if (original) original.enabled = false;
        isUsingController = controller;
        movementInput = Vector2.zero;
    }

    internal void ReleaseSeatInput()
    {
        movementInput = Vector2.zero;
        IsInteractHeld = false;
        UsesSeatInput = false;
        var original = GetComponent<PlayerInput>();
        if (original) original.enabled = true;
        OnEnable();
    }

    internal void ApplySeatInput(AvenueCommands frame)
    {
        bool live = canMove && health.IsAlive() && Time.timeScale > 0f &&
            !CampaignJourneyPopup.IsOpen && !CampaignControlMenu.Blocking;
        movementInput = live ? frame.Move : Vector2.zero;
        IsInteractHeld = live && frame.Hold(AvenueButtons.Interact);
        if (live && frame.Aim != Vector2.zero) seatAngle = Mathf.Atan2(frame.Aim.y, frame.Aim.x) * Mathf.Rad2Deg;
        if (live && frame.Tap(AvenueButtons.Fire))
        {
            seatFiring = true;
            OnShootButtonDown?.Invoke();
        }
        if (seatFiring && (!live || !frame.Hold(AvenueButtons.Fire)))
        {
            seatFiring = false;
            OnShootButtonUp?.Invoke();
        }
        if (!live) return;
        if (frame.Tap(AvenueButtons.Flash)) GetComponent<BeamMeleeAttack>()?.FireBeam();
        if (frame.Tap(AvenueButtons.Reload)) OnReload?.Invoke();
        if (frame.Tap(AvenueButtons.Dash) && CampaignMissionRuntime.Active?.SkillEffect(CampaignSkillEffectType.ExtraDash).x > 0f)
            OnDash?.Invoke();
        if (frame.Tap(AvenueButtons.Interact)) OnInteract?.Invoke();
    }
    public event Action DashPerformed;
    public void NotifyDashPerformed() => DashPerformed?.Invoke();
    // Keep melee disabled for the player and clones, including legacy input overrides.
    public bool CanPerformMelee => false;
    private bool canMove = true;
    private bool allowPauseInputWhenCantMove = false;
    private bool pauseInputBlocked = false;
    [SerializeField] private float pauseDelayAfterSceneStart_TechBooh = 2f;
    private float sceneStartRealtime_TechBooh;

    public GunManager gunManager;


    private void Awake()
    {
        if (mainCamera == null && !isOnMenu) mainCamera = Camera.main;
        playerInput = GetComponent<PlayerInput>();
        if (isOnMenu == false)
            health = GetComponent<Health>();

        // TechBooh: this input handler may survive scene changes.
        // Restart the pause delay on every scene load,
        // not only in Start.
        sceneStartRealtime_TechBooh = Time.unscaledTime;
        SceneManager.sceneLoaded -= HandleSceneLoaded_TechBooh;
        SceneManager.sceneLoaded += HandleSceneLoaded_TechBooh;

    }

    private void OnEnable()
    {
        if (UsesSeatInput) return;
        ApplyConsoleOnlyInputMode();
        if (playerInput) CampaignControls.ApplySaved(playerInput.actions);
        SetInputPromptDevice_TechBooh(CampaignControls.DeviceType);
        flashAction = playerInput?.actions.FindAction("Player/Flash");
        if (flashAction != null) flashAction.performed += ReadFlashInput;
    }

    private void OnDisable()
    {
        if (flashAction != null) flashAction.performed -= ReadFlashInput;
    }
    void Start()
    {
        changeGunDelayTimer = changeGunDelay;
        if(isOnMenu == false)
            playerMovement = GetComponent<PlayerMovement>();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded_TechBooh;
    }

    private void Update()
    {
        if(changeGunDelayTimer >0)
        {
            changeGunDelayTimer -= Time.deltaTime;
        }

        if (UsesSeatInput || CampaignControlMenu.Blocking) return;
        if (CurrentPromptDevice != CampaignControls.DeviceType)
            SetInputPromptDevice_TechBooh(CampaignControls.DeviceType);
        if (isOnMenu) return;
        if (canMove == false) return;
        
        if(playerClone == false)
        {
            if (health.GetCurrentHealth() <= 0) return;
        }

        if (!CampaignMissionRuntime.Active && !CampaignBaseController.Active) ScrollMouse();
        ReadNumKeys();
    }

    void FixedUpdate()
    {
        if (isOnMenu || skillCheckMovementLocked || playerMovement == null) return;
        if(playerClone == false) //Apply only to the real player, not the clone.
        {
            if (canMove == false || health.GetCurrentHealth() <= 0 ) return;
        }

        playerMovement.Move(new Vector2(movementInput.x, movementInput.y));
    }

    public void ReadMoveInput(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);
        movementInput = context.ReadValue<Vector2>();
    }

    public Vector2 GetLeftAnalogInput()
    {
        return skillCheckMovementLocked ? Vector2.zero : movementInput;
    }

    public void ReadAimInput(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);
        newJoystickAim = context.ReadValue<Vector2>();
    }

    private void UpdateInputDeviceFromContext_TechBooh(InputAction.CallbackContext context)
    {
        // Canceled input often means a button on the previous device was released;
        // it must not replace prompts for the player's latest actual input.
        if (context.phase == InputActionPhase.Canceled)
        {
            return;
        }

        InputDevice inputDevice = context.control?.device;
        if (inputDevice is Gamepad || inputDevice is Keyboard || inputDevice is Mouse)
        {
            SetInputPromptDevice_TechBooh(CampaignControls.Detect(inputDevice));
        }
    }

    public Vector2 GetRightAnalogInput()
    {
        return newJoystickAim;
    }

    private void ReadNumKeys()
    {
        if (playerClone) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            OnKey1?.Invoke();
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            OnKey2?.Invoke();
        }
        else if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            OnKey3?.Invoke();
        }
        else if (Input.GetKeyDown(KeyCode.Alpha4))
        {
            OnKey4?.Invoke();
        }
    }

    private void ScrollMouse()
    {
        if (CampaignMissionRuntime.Active) return;
        if (playerClone) return;
        if (canMove == false || health.GetCurrentHealth() <= 0) return;
        float mouseScroll = Input.mouseScrollDelta.y;
        if(Mathf.Abs(mouseScroll) > Mathf.Epsilon) //If nonzero,
        {
            if(mouseScroll > 0)
            {
                OnMouseScrollUp?.Invoke();
            }
            else
            {
                OnMouseScrollDown?.Invoke();
            }
        }
    }

    private readonly List<Collider2D> aimHits = new();
    internal bool HasAutomaticTarget => CampaignAccess.AutoAim && aimFrame == Time.frameCount &&
        (aimHeart && aimHeart.Vulnerable || aimTarget && aimTarget.isActiveAndEnabled && aimTarget.currentHealth > 0f);
    private SacrificeHeart aimHeart;
    private int aimFrame = -1;
    private EnemyHealth aimTarget;

    private bool TryNearestAngle(out float angle)
    {
        Vector2 origin = transform.position;
        if (aimFrame != Time.frameCount)
        {
            aimFrame = Time.frameCount;
            aimTarget = null;
            aimHeart = null;
            var camera = mainCamera ? mainCamera : Camera.main;
            float range = camera && camera.orthographic
                ? camera.orthographicSize * (camera.aspect + 1f) * 2f : 32f;
            float best = range * range;
            var heart = CampaignMissionRuntime.Active?.Heart;
            if (heart && heart.Vulnerable)
            {
                Vector3 view = camera ? camera.WorldToViewportPoint(heart.transform.position) : new Vector3(.5f, .5f, 1);
                if (view.z > 0 && view.x >= 0 && view.x <= 1 && view.y >= 0 && view.y <= 1)
                {
                    aimHeart = heart;
                    best = ((Vector2)heart.transform.position - origin).sqrMagnitude;
                }
            }
            Physics2D.OverlapCircle(origin, range, new ContactFilter2D { useTriggers = true }, aimHits);
            foreach (var hit in aimHits)
            {
                var enemy = hit.GetComponentInParent<EnemyHealth>();
                if (!enemy || !enemy.isActiveAndEnabled || enemy.currentHealth <= 0f) continue;
                Vector3 point = enemy.transform.position;
                float distance = ((Vector2)point - origin).sqrMagnitude;
                if (distance >= best) continue;
                if (camera)
                {
                    Vector3 v = camera.WorldToViewportPoint(point);
                    if (v.z <= 0 || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) continue;
                }
                best = distance;
                aimHeart = null;
                aimTarget = enemy;
            }
        }
        angle = 0f;
        Transform target = aimHeart && aimHeart.Vulnerable ? aimHeart.transform :
            aimTarget && aimTarget.isActiveAndEnabled && aimTarget.currentHealth > 0f ? aimTarget.transform : null;
        if (!target) return false;
        Vector2 delta = (Vector2)target.position - origin;
        angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        return true;
    }

    public float GetAimAngle()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
        if (UsesSeatInput && PlaytestSession.Active) return seatAngle;
#endif
        if (!playerClone && canMove && CampaignAccess.AutoAim && CampaignCombatRules.IsCampaignMission &&
            health && health.IsAlive() && TryNearestAngle(out float automatic)) return automatic;
        if (UsesSeatInput) return seatAngle;
        if(playerClone == false)
        {
            if (canMove == false) return 0;
            if (health.GetCurrentHealth() <= 0) return 0;
        }

        if(isUsingController)
       {
            float angle;
            Vector2 joystickAim = new(newJoystickAim.x, newJoystickAim.y);

            //Debug.Log("joystick aim magnitude: " + joystickAim.magnitude);

            if(joystickAim.magnitude > 0.2f) //is Aiming with the analog stick
            {
                angle = Mathf.Atan2(joystickAim.y, joystickAim.x) * Mathf.Rad2Deg;
                oldJoystickAim = joystickAim;
                return angle;

            }
            else //is not aiming. Analog stick is on rest postion
            {
                //This is necessary because the player was always aiming at 0 degres when not aiming with the analog. It shhould be aiming in the last direction it was aiming
                angle = Mathf.Atan2(oldJoystickAim.y, oldJoystickAim.x) * Mathf.Rad2Deg;
                //oldJoystickAim = joystickAim;
                return angle;
            }
            
       }
        else //is using a mouse
        {
            Vector2 mouse = Input.mousePosition;
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null) return 0f;
            Vector3 screenPoint = mainCamera.WorldToScreenPoint(transform.position);

            //Find the vector from screen center to the mouse and calculate its angle.
            return Mathf.Atan2(mouse.y - screenPoint.y, mouse.x - screenPoint.x) * Mathf.Rad2Deg;

        }
       


    }

    /// <summary>
    /// Get movement angle for the dash impulse.
    /// </summary>
    /// <returns></returns>
    public float GetMovementAngle()
    {
        float angle;
        angle = Mathf.Atan2(movementInput.y, movementInput.x) * Mathf.Rad2Deg;
        return angle;
    }
    public Vector2 GetMovementInput()
    {
        return skillCheckMovementLocked ? Vector2.zero : movementInput;
    }

    public void SetIfItsUsingController(bool isUsingController)
    {
        if (IsConsoleOnlyInputBuild() && isUsingController == false)
        {
            return;
        }

        InputPromptDeviceType deviceType = isUsingController
            ? InputPromptDeviceDetector_TechBooh.DetectCurrentGamepad()
            : InputPromptDeviceType.KeyboardMouse;

        SetInputPromptDevice_TechBooh(deviceType);
    }

    private void SetInputPromptDevice_TechBooh(InputPromptDeviceType deviceType)
    {
        bool usingController = deviceType != InputPromptDeviceType.KeyboardMouse;

        if (IsConsoleOnlyInputBuild() && usingController == false)
        {
            return;
        }

        CampaignControls.Observe(deviceType);
        // Raise the event when switching between controller families too,
        // even when the controller-used boolean remains unchanged.
        if (CurrentPromptDevice == deviceType && isUsingController == usingController)
        {
            return;
        }

        CurrentPromptDevice = deviceType;
        isUsingController = usingController;
        Cursor.visible = !usingController;
        OnControllerChange?.Invoke();
        Debug.Log($"Input prompts alterados para: {deviceType}");
    }

    // Blocking movement also stops firing and clears cached movement/aim input. Scene/menu instances
    // calling this must provide the required GunManager reference.
    public void SetSkillCheckMovementLocked(bool locked)
    {
        skillCheckMovementLocked = locked;
        if (locked) GetComponent<PlayerMovement>()?.StopImmediately();
    }

    public bool MovementInputEnabled => canMove;
    public bool PauseInputBlocked => pauseInputBlocked;

    public void SetCanMove(bool canMove)
    {
        this.canMove = canMove;
        if (canMove == false)
        {
            IsInteractHeld = false;
            gunManager?.StopShooting(); //Stop shooting while movement is blocked.
            movementInput = Vector2.zero; //Clear movement input.
            newJoystickAim = Vector2.zero; //Clear aim input.
        }
    }

    public void SetAllowPauseInputWhenCantMove(bool allow)
    {
        allowPauseInputWhenCantMove = allow;
    }

    public void SetPauseInputBlocked(bool blocked)
    {
        pauseInputBlocked = blocked;
    }

    private void ApplyConsoleOnlyInputMode()
    {
        if (playerClone) return;

        if (!IsConsoleOnlyInputBuild())
        {
            foreach (InputDevice device in InputSystem.devices)
            {
                if ((device is Keyboard || device is Mouse) && !device.enabled)
                    InputSystem.EnableDevice(device);
            }

            if (playerInput != null) playerInput.neverAutoSwitchControlSchemes = false;
            return;
        }

        DisableDeviceIfPresent(Keyboard.current);
        DisableDeviceIfPresent(Mouse.current);

        if (playerInput != null)
        {
            playerInput.neverAutoSwitchControlSchemes = true;
        }

        SetIfItsUsingController(true);
        Cursor.visible = false;
    }

    private void DisableDeviceIfPresent(InputDevice device)
    {
        if (device == null) return;
        if (!device.enabled) return;

        InputSystem.DisableDevice(device);
    }

    // This selects input behavior only. It does not implement platform user assignment,
    // controller-loss handling, or console services; those require separate integration.
    private bool IsConsoleOnlyInputBuild()
    {

        if (disableMouseAndKeyboard) return true;
#if UNITY_PS4 || UNITY_PS5 || UNITY_SWITCH || UNITY_GAMECORE || UNITY_XBOXONE
        return true;
#else
        return false;
#endif
    }

    #region readInput

    public void ReadReloadInput(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);

        if(playerClone == false)
        {
            if (canMove == false || health.GetCurrentHealth() <= 0) return;

        }

        if (context.action.triggered)
        {
            Aux.Print("Reloading...", showDebug);
            OnReload?.Invoke();
        }
    }

    public void ReadSpecialAttackInput(InputAction.CallbackContext context)
    {
        // Space is reserved for campaign prompts and timing checks, never the legacy clone.
        if (CampaignBaseController.Active || CampaignMissionRuntime.Active) return;
        UpdateInputDeviceFromContext_TechBooh(context);

        if (playerClone) return;

        if (canMove == false || health.GetCurrentHealth() <= 0) return;
        if (context.phase == InputActionPhase.Started)
        {
            Aux.Print("shoot special", showDebug);
            OnSpecialAttackButtonDown?.Invoke();
        }
        if (context.phase == InputActionPhase.Canceled)
        {
            Aux.Print("released MMB", showDebug);
            OnMiddleMouseButtonUp?.Invoke();
        }

    }

    // public void ReadMapInput(InputAction.CallbackContext context)
    // {
    //     if (playerClone) return;
    //     if (context.phase == InputActionPhase.Started)
    //     {
    //        // OnMap?.Invoke();
    //     }

    // }
    public void Shoot(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);
        if (CampaignJourneyPopup.IsOpen) return;

        if(playerClone == false)
        {
            if(health.GetCurrentHealth() <= 0) //makes it stop shooting when dead
            {
                OnShootButtonUp?.Invoke();
            }

        }
        if (canMove == false)
        {
            Debug.Log("Tentou usar o botao de Shoot quando o player nao podia se mover");
            return;
        }

        if (context.phase == InputActionPhase.Started)
        {
            Aux.Print("Atira", showDebug);
            OnShootButtonDown?.Invoke();
        }
        if (context.phase == InputActionPhase.Canceled)
        {
            Aux.Print("soltou o bota de atirar", showDebug);
            OnShootButtonUp?.Invoke();
        }
    }

    private void ReadFlashInput(InputAction.CallbackContext context)
    {
        if (CampaignJourneyPopup.IsOpen)
        {
            CampaignJourneyPopup.PracticeRecharge(this);
            return;
        }
        if (!isOnMenu && !playerClone && canMove && health != null && health.GetCurrentHealth() > 0f &&
            TINS.Campaign.CampaignCombatRules.IsCampaignMission &&
            TryGetComponent(out BeamMeleeAttack flash))
        {
            UpdateInputDeviceFromContext_TechBooh(context);
            flash.FireBeam();
        }
    }

    // Existing PlayerInput prefabs still reference this callback.
    public void ReadMeleeInput(InputAction.CallbackContext context)
    {
        if (!CanPerformMelee) return;
        if (context.performed) OnMeleeButtonDown?.Invoke();
        else if (context.canceled) OnMeleeButtonUp?.Invoke();
    }

    public void ReadInteractInput(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);
        if (context.canceled || CampaignControlMenu.Blocking || CampaignJourneyPopup.IsOpen)
        {
            IsInteractHeld = false;
            return;
        }
        IsInteractHeld = context.ReadValueAsButton();

        if (playerClone && !forceReadKey) return;
        if (context.action.triggered)
        {
            OnInteract?.Invoke();
            Aux.Print("Interact", showDebug);
        }
    }


    public void ReadPauseInput(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);
        if (!context.performed || CampaignControlMenu.Blocking || CampaignJourneyPopup.IsOpen) return;
        if (!playerClone && CampaignBaseController.Active != null &&
            CampaignBaseController.Active.TryRequestPause()) return;
        if (!playerClone && CampaignMissionRuntime.Active != null &&
            CampaignMissionRuntime.Active.TryRequestPause(this)) return;

        if (forceReadKey)
        {
            OnEscape?.Invoke();
            return;
        }

        if (playerClone) return;

        //When movement is blocked and gameplay is not paused, block pause input too.
        //Prevent Escape from opening pause during dialogue.
        if (pauseInputBlocked) return;
        if (PlayFeedbacks.IsPauseBlockedByFeedback_TechBooh) return;
        if (CanReadPauseAfterSceneStart_TechBooh() == false) return;
        if(canMove == false && allowPauseInputWhenCantMove == false && Time.deltaTime > Mathf.Epsilon) return;
        if (health.IsAlive() == false) return;

        OnEscape?.Invoke();
    }

    public void ReadMenuB(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);
        if (CampaignJourneyPopup.IsOpen) return;

        if (forceReadKey && context.action.triggered) OnMenuB?.Invoke();

        if (playerClone) return;
        if (context.action.triggered)
        {
            OnMenuB?.Invoke();
            Aux.Print("OnMenuB", showDebug);
        }
    }

    public void ReadMenuY(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);

        if (forceReadKey && context.action.triggered) OnMenuY?.Invoke();

        if (playerClone) return;
        if (context.action.triggered)
        {
            OnMenuY?.Invoke();
            Aux.Print("OnMenuY", showDebug);
        }
    }

    public void ReadInventoryInput(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);

        // Tab, I and gamepad Select share RB's InventoryMenu action. The ship has no RB inventory.
        if (CampaignBaseController.Active != null || CampaignJourneyPopup.IsOpen) return;
        if (!playerClone && CampaignMissionRuntime.Active != null)
        {
            if (context.performed && !CampaignControlMenu.Blocking && !HasCampaignOverride(context.control))
                CampaignMissionRuntime.Active.TryRequestPause(this);
            return;
        }
        if (forceReadKey && context.action.triggered) OnInventory?.Invoke();

        if (playerClone) return;
        if (pauseInputBlocked) return;
        if (canMove == false && allowPauseInputWhenCantMove == false && Time.deltaTime > Mathf.Epsilon) return;
        if (health.IsAlive() == false) return;

        if (context.action.triggered)
        {
            OnInventory?.Invoke();
        }
    }

    private static bool HasCampaignOverride(InputControl control)
    {
        if (control == null) return false;
        string layout = control.device is Gamepad ? "<Gamepad>" : "<Keyboard>";
        return CampaignControls.RemappedTo(layout + control.path.Substring(control.device.path.Length));
    }

    public void ReadChangeGun(InputAction.CallbackContext context)
    {
        if (CampaignMissionRuntime.Active) return;
        if ((CampaignMissionRuntime.Active || CampaignBaseController.Active) &&
            (context.control?.device is Mouse || HasCampaignOverride(context.control))) return;
        UpdateInputDeviceFromContext_TechBooh(context);

        if (playerClone) return;
        if (canMove == false || health.GetCurrentHealth() <= 0 || changeGunDelayTimer > 0) return;
        var value = context.ReadValue<float>();

        if (value > 0)
        {
            OnMouseScrollUp?.Invoke();
        }
        else
        {
            OnMouseScrollDown?.Invoke();
        }

        changeGunDelayTimer = changeGunDelay;
    }


    public void ReadDash(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);
        if (CampaignBaseController.Active != null || CampaignJourneyPopup.IsOpen) return;
        if (CampaignMissionRuntime.Active != null &&
            CampaignMissionRuntime.Active.SkillEffect(CampaignSkillEffectType.ExtraDash).x <= 0f) return;

        if (playerClone == false) //Clones bypass this check.
        {
            if (canMove == false || health.GetCurrentHealth() <= 0) return;

        }
        if (context.action.triggered)
        {
            OnDash?.Invoke();
        }
    }

    /// <summary>
    /// Left shoulder corresponds to PlayStation L1.
    /// </summary>

    public void ReadLeftShoulderInput(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);

        if (playerClone) return; // Ignore player clones.
        //if (canMove == false || health.GetCurrentHealth() <= 0) return; // Check whether the player can move and is alive.

        if (context.action.triggered)
        {
            OnLeftShoulderDown?.Invoke(); // Raise the left-shoulder event.
        }
        if(context.phase == InputActionPhase.Canceled)
        {
            OnLeftShoulderUp?.Invoke();
        }
    }

    /// <summary>
    /// Right shoulder corresponds to PlayStation R1.
    /// </summary>
    public void ReadRightShoulderInput(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);

        if (playerClone) return; // Ignore player clones.
       // if (canMove == false || health.GetCurrentHealth() <= 0) return; // Check whether the player can move and is alive.

        if (context.action.triggered)
        {
            OnRightShoulderDown?.Invoke(); // Raise the right-shoulder event.
        }
        if (context.phase == InputActionPhase.Canceled)
        {
            OnRightShoulderUp?.Invoke();
        }
    }

    public bool GetIsClone()
    {
        return playerClone;
    }

    // Only the F9/action entry point is Editor-gated below. Other debug components and public cheat
    // methods are not automatically excluded from release builds by this guard.
    public void ReadCheatInput(InputAction.CallbackContext context)
    {
        UpdateInputDeviceFromContext_TechBooh(context);

#if UNITY_EDITOR

        if (CampaignMissionRuntime.Active != null) return;
        if (forceReadKey && context.action.triggered) OnCheat?.Invoke();
        if (playerClone) return;
        if (pauseInputBlocked) return;
        if (context.action.triggered)
        {
            OnCheat?.Invoke();
        }
#endif
    }

    private bool CanReadPauseAfterSceneStart_TechBooh()
    {
        if (isOnMenu)
        {
            return true;
        }

        return Time.unscaledTime - sceneStartRealtime_TechBooh >= pauseDelayAfterSceneStart_TechBooh;
    }

    private void HandleSceneLoaded_TechBooh(Scene scene, LoadSceneMode loadSceneMode)
    {
        // TechBooh: restart the pause-blocking window after a scene load
        // so the menu cannot appear over the entry transition.
        sceneStartRealtime_TechBooh = Time.unscaledTime;
    }

    #endregion

}
