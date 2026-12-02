using KevinIglesias;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public sealed class MotionPilotPlayback : MonoBehaviour
{
    private const float MovingTurnSpeed = 120f;
    private const float StationaryTurnSpeed = 90f;
    internal const float LocomotionAcceleration = 3.5f;
    internal const float BlendStateTransitionDuration = 0.25f;
    private const string AimParameter = "MotionPilotAim";
    private const string FireParameter = "MotionPilotFire";
    private const string ReloadParameter = "MotionPilotReload";
    private const string GrenadeParameter = "MotionPilotGrenade";
    internal const string LocomotionSpeedParameter = "MotionPilotSpeed";
    private const string CombatLayerName = "Motion Pilot Combat";

    public HumanSoldierController authorDemo;
    public Transform subject;
    public Camera frontCamera;
    public Camera sideCamera;
    public MotionPilotKneelAction kneelAction;

    private int movementLayer;
    private int combatLayer;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private bool blockInputUntilReleased;
    private bool combatAimInput;
    private bool combatFireInput;
    private bool combatReloadInput;
    private bool combatGrenadeInput;
    private bool combatInputOverride;
    private bool continuousLocomotion;
    private bool phaseAlignedLocomotion;
    private bool usingBlendState;
    private float currentSpeed;
    private string combatFeedback = "";
    public MotionPilotMovement CurrentMovement { get; private set; }
    public MotionPilotTurnCandidate TurnCandidate { get; private set; }
    public bool ContinuousLocomotion => continuousLocomotion;
    public bool PhaseAlignedLocomotion => phaseAlignedLocomotion;
    public float CurrentSpeed => currentSpeed;
    public string CombatStatus { get; private set; } = "持枪";
    public string CombatFeedback => combatFeedback;

#if UNITY_EDITOR
    private int reviewForward;
    private int reviewTurn;
    private bool reviewRun;
    private bool reviewSprint;
    private bool reviewInputOverride;
    private bool reviewKneelRequest;
#endif

    private void Start()
    {
        if (kneelAction == null) kneelAction = GetComponent<MotionPilotKneelAction>();
        if (authorDemo == null || authorDemo.animator == null || subject == null ||
            frontCamera == null || sideCamera == null || kneelAction == null)
        {
            enabled = false;
            throw new System.InvalidOperationException("Motion pilot scene references are missing.");
        }
        kneelAction.playback = this;

        movementLayer = authorDemo.animator.GetLayerIndex("Movement");
        combatLayer = authorDemo.animator.GetLayerIndex(CombatLayerName);
        if (movementLayer < 0)
        {
            enabled = false;
            throw new System.InvalidOperationException("The author controller has no Movement layer.");
        }
        foreach (MotionPilotTurnCandidate candidate in System.Enum.GetValues(typeof(MotionPilotTurnCandidate)))
        foreach (MotionPilotMovement movement in System.Enum.GetValues(typeof(MotionPilotMovement)))
        {
            string path = "Movement." + StateName(movement, candidate);
            if (authorDemo.animator.HasState(movementLayer, Animator.StringToHash(path))) continue;
            enabled = false;
            throw new System.InvalidOperationException(
                "The pilot controller is missing " + path + ". Use Tools > Motion Pilot > Rebuild playable scene.");
        }
        if (!authorDemo.animator.HasState(movementLayer, Animator.StringToHash("Movement.LocomotionBlend")))
        {
            enabled = false;
            throw new System.InvalidOperationException(
                "The pilot controller is missing Movement.LocomotionBlend. Rebuild the pilot scene.");
        }
        if (!authorDemo.animator.HasState(movementLayer, Animator.StringToHash("Movement.LocomotionBlendAligned")))
        {
            enabled = false;
            throw new System.InvalidOperationException(
                "The pilot controller is missing Movement.LocomotionBlendAligned. Rebuild the pilot scene.");
        }
        if (combatLayer < 0 ||
            !authorDemo.animator.HasState(combatLayer, Animator.StringToHash(CombatLayerName + ".Lowered")) ||
            !authorDemo.animator.HasState(combatLayer, Animator.StringToHash(CombatLayerName + ".Aiming")) ||
            !authorDemo.animator.HasState(combatLayer, Animator.StringToHash(CombatLayerName + ".Shooting")) ||
            !authorDemo.animator.HasState(combatLayer, Animator.StringToHash(CombatLayerName + ".Reloading")) ||
            !authorDemo.animator.HasState(combatLayer, Animator.StringToHash(CombatLayerName + ".ThrowGrenade")))
        {
            enabled = false;
            throw new System.InvalidOperationException(
                "The pilot controller is missing its rifle combat layer. Rebuild the pilot scene.");
        }

        MotionPilotHud hud = GetComponent<MotionPilotHud>();
        if (hud == null) hud = gameObject.AddComponent<MotionPilotHud>();
        hud.playback = this;
        authorDemo.equippedWeapon = SoldierWeapons.Rifle;
        authorDemo.position = SoldierPosition.StandUp;
        authorDemo.action = SoldierAction.Nothing;
        authorDemo.movement = SoldierMovement.NoMovement;
        CurrentMovement = MotionPilotMovement.Idle;
        TurnCandidate = MotionPilotTurnCandidate.FixedRate;
        startPosition = subject.position;
        startRotation = subject.rotation;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        int forward = 0;
        int turn = 0;
        bool run = false;
        bool sprint = false;
        bool aim = false;
        bool fire = false;
        bool reload = false;
        bool grenade = false;
        bool kneelRequest = false;
#if UNITY_EDITOR
        if (reviewInputOverride)
        {
            forward = reviewForward;
            turn = reviewTurn;
            run = reviewRun;
            sprint = reviewSprint;
            aim = combatAimInput;
            fire = combatFireInput;
            reload = combatReloadInput;
            grenade = combatGrenadeInput;
        }
        else
#endif
        {
            if (!Application.isFocused)
                blockInputUntilReleased = true;

            if (Application.isFocused)
            {
#if !UNITY_EDITOR
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Application.Quit();
                    return;
                }
#endif
                if (blockInputUntilReleased)
                {
                    if (!AnyPilotInputPressed())
                        blockInputUntilReleased = false;
                }

                if (!blockInputUntilReleased)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1))
                        SetTurnCandidate(MotionPilotTurnCandidate.FixedRate);
                    else if (Input.GetKeyDown(KeyCode.Alpha2))
                        SetTurnCandidate(MotionPilotTurnCandidate.Hybrid);
                    else if (Input.GetKeyDown(KeyCode.Alpha3) &&
                        CurrentMovement == MotionPilotMovement.Idle && System.Math.Abs(currentSpeed) < 0.01f)
                        SetContinuousLocomotion(!continuousLocomotion);
                    else if (Input.GetKeyDown(KeyCode.Alpha4) &&
                        CurrentMovement == MotionPilotMovement.Idle && System.Math.Abs(currentSpeed) < 0.01f)
                        SetContinuousLocomotion(true, !phaseAlignedLocomotion);

                    if (!blockInputUntilReleased)
                    {
                        forward = MotionPilotInput.Axis(
                            IsPressed(KeyCode.W, KeyCode.UpArrow), IsPressed(KeyCode.S, KeyCode.DownArrow));
                        turn = MotionPilotInput.Axis(
                            IsPressed(KeyCode.D, KeyCode.RightArrow), IsPressed(KeyCode.A, KeyCode.LeftArrow));
                        run = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                        sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                        kneelRequest = Input.GetKeyDown(KeyCode.K);
                    }
                }
            }
            if (Application.isFocused && !blockInputUntilReleased)
            {
                aim = Input.GetMouseButton(1);
                fire = Input.GetMouseButtonDown(0);
                reload = Input.GetKeyDown(KeyCode.R);
                grenade = Input.GetKeyDown(KeyCode.G);
            }
        }

        bool allowKneelInput = Application.isFocused && !blockInputUntilReleased;
#if UNITY_EDITOR
        if (reviewInputOverride)
        {
            allowKneelInput = true;
            kneelRequest = reviewKneelRequest;
            reviewKneelRequest = false;
        }
#endif
        if (allowKneelInput && kneelRequest &&
            CurrentMovement == MotionPilotMovement.Idle && forward == 0 && turn == 0 &&
            System.Math.Abs(currentSpeed) < 0.01f && !aim && !fire && !reload && !grenade &&
            CombatStatus == "持枪" && kneelAction != null)
            kneelAction.TryStartRandom();

        bool kneelActive = kneelAction != null && kneelAction.IsActive;
        if (kneelActive)
        {
            forward = 0;
            turn = 0;
            run = false;
            sprint = false;
        }

        if (TurnCandidate == MotionPilotTurnCandidate.FixedRate || forward != 0)
        {
            float turnSpeed = forward == 0 ? StationaryTurnSpeed : MovingTurnSpeed;
            subject.Rotate(Vector3.up, turn * turnSpeed * deltaTime, Space.World);
        }
        MotionPilotMovement movement = kneelActive ? MotionPilotMovement.Idle :
            MotionPilotInput.Movement(forward, turn, run, sprint, TurnCandidate);
        SoldierMovement authorMovement = movement == MotionPilotMovement.ForwardWalk ? SoldierMovement.Walk :
            movement == MotionPilotMovement.ForwardRun ? SoldierMovement.Run : SoldierMovement.NoMovement;
        float targetSpeed = MotionPilotInput.SignedSpeed(movement);
        bool supportsContinuousBlend = movement == MotionPilotMovement.Idle ||
            movement == MotionPilotMovement.ForwardWalk || movement == MotionPilotMovement.ForwardRun;
        if (kneelActive)
        {
            currentSpeed = 0f;
            usingBlendState = false;
            authorDemo.animator.SetFloat(LocomotionSpeedParameter, 0f);
        }
        else if (continuousLocomotion && supportsContinuousBlend)
            currentSpeed = MotionPilotInput.MoveTowards(currentSpeed, targetSpeed, LocomotionAcceleration * deltaTime);
        else
            currentSpeed = targetSpeed;

        bool blendState = continuousLocomotion && supportsContinuousBlend &&
            (movement != MotionPilotMovement.Idle || currentSpeed > 0.05f);
        if (!kneelActive && blendState)
        {
            authorDemo.animator.SetFloat(LocomotionSpeedParameter, currentSpeed);
            if (!usingBlendState)
                authorDemo.animator.CrossFadeInFixedTime(
                    phaseAlignedLocomotion ? "Movement.LocomotionBlendAligned" : "Movement.LocomotionBlend",
                    BlendStateTransitionDuration, movementLayer);
        }
        else if (!kneelActive && (movement != CurrentMovement || usingBlendState))
        {
            authorDemo.animator.ResetTrigger(authorDemo.movement.ToString());
            authorDemo.animator.ResetTrigger(authorMovement.ToString());
            float transitionDuration = usingBlendState ? BlendStateTransitionDuration : 0.1f;
            authorDemo.animator.CrossFadeInFixedTime(
                "Movement." + StateName(movement, TurnCandidate), transitionDuration, movementLayer);
        }
        usingBlendState = blendState;
        CurrentMovement = movement;
        authorDemo.movement = authorMovement;
        if (!kneelActive)
            subject.position += subject.forward * (currentSpeed * deltaTime);
        if (kneelActive)
            kneelAction.Advance(deltaTime);
        kneelActive = kneelAction != null && kneelAction.IsActive;
        bool fired = UpdateCombat(kneelActive ? kneelAction.AimEnabled : aim,
            kneelActive ? kneelAction.FirePending : fire,
            kneelActive ? false : reload,
            kneelActive ? false : grenade,
            forward == 0 && turn == 0);
        if (kneelActive && fired)
            kneelAction.ConsumeFire();
    }

    internal void OnKneelActionStarted()
    {
        currentSpeed = 0f;
        CurrentMovement = MotionPilotMovement.Idle;
        authorDemo.movement = SoldierMovement.NoMovement;
        usingBlendState = false;
        authorDemo.animator.SetFloat(LocomotionSpeedParameter, 0f);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            blockInputUntilReleased = true;
    }

    private void LateUpdate()
    {
        PositionCamera(frontCamera, subject, new Vector3(3f, 2f, -4f));
        PositionCamera(sideCamera, subject, new Vector3(-4.5f, 1.65f, 0f));
    }

#if UNITY_EDITOR
    public void SetReviewInput(int forward, int turn, bool run, bool aim, bool fire, bool reload,
        bool grenade = false, bool sprint = false)
    {
        if (forward < -1 || forward > 1)
            throw new System.ArgumentOutOfRangeException(nameof(forward));
        if (turn < -1 || turn > 1)
            throw new System.ArgumentOutOfRangeException(nameof(turn));
        reviewInputOverride = true;
        reviewForward = forward;
        reviewTurn = turn;
        reviewRun = run;
        reviewSprint = sprint;
        combatAimInput = aim;
        combatFireInput = fire;
        combatReloadInput = reload;
        combatGrenadeInput = grenade;
        combatInputOverride = true;
    }

    public void RequestReviewKneel()
    {
        if (!reviewInputOverride)
            throw new System.InvalidOperationException("Set review input before requesting a review kneel.");
        reviewKneelRequest = true;
    }
#endif

    private bool UpdateCombat(bool aim, bool fire, bool reload, bool grenade, bool stationary)
    {
        Animator animator = authorDemo.animator;
        bool fired = false;
        if (!Application.isFocused && !combatInputOverride)
        {
            aim = false;
            fire = false;
            reload = false;
            grenade = false;
        }
        animator.SetBool(AimParameter, aim);
        combatFeedback = "";

        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(combatLayer);
        bool transitioning = animator.IsInTransition(combatLayer);
        AnimatorStateInfo next = transitioning ? animator.GetNextAnimatorStateInfo(combatLayer) : current;
        bool busy = IsActionState(current) || (transitioning && IsActionState(next));
        bool aimingReady = !transitioning && current.shortNameHash == Animator.StringToHash("Aiming");

        if (grenade)
        {
            if (!stationary || aim || fire || reload || transitioning || !IsNamedState(current, "Lowered"))
                combatFeedback = "停步并放下步枪后再投掷";
            else
                animator.SetTrigger(GrenadeParameter);
        }

        if (fire)
        {
            if (!aim)
                combatFeedback = "按住鼠标右键瞄准后再射击";
            else if (!aimingReady || busy)
                combatFeedback = "动作过渡中，请稍候";
            else
            {
                animator.SetTrigger(FireParameter);
                fired = true;
            }
        }

        if (reload)
        {
            if (busy)
                combatFeedback = "当前动作尚未完成";
            else
                animator.SetTrigger(ReloadParameter);
        }

        current = animator.GetCurrentAnimatorStateInfo(combatLayer);
        transitioning = animator.IsInTransition(combatLayer);
        next = transitioning ? animator.GetNextAnimatorStateInfo(combatLayer) : current;
        if (IsNamedState(next, "ThrowGrenade"))
            CombatStatus = transitioning ? "投掷手雷（动作过渡）" : "投掷手雷";
        else if (IsNamedState(next, "Shooting"))
            CombatStatus = transitioning ? "射击（动作过渡）" : "射击";
        else if (IsNamedState(next, "Reloading"))
            CombatStatus = transitioning ? "装填（动作过渡）" : "装填";
        else if (aim && (IsNamedState(next, "Aiming") || transitioning))
            CombatStatus = transitioning ? "举枪瞄准（过渡）" : "举枪瞄准";
        else
            CombatStatus = "持枪";
        return fired;
    }

    private static bool IsActionState(AnimatorStateInfo state)
    {
        return IsNamedState(state, "Shooting") || IsNamedState(state, "Reloading") ||
            IsNamedState(state, "ThrowGrenade");
    }

    private static bool IsNamedState(AnimatorStateInfo state, string name)
    {
        return state.shortNameHash == Animator.StringToHash(name);
    }

    public void SetTurnCandidate(MotionPilotTurnCandidate candidate)
    {
        if (candidate != MotionPilotTurnCandidate.FixedRate && candidate != MotionPilotTurnCandidate.Hybrid)
            throw new System.ArgumentOutOfRangeException(nameof(candidate));
        if (candidate == TurnCandidate) return;

        TurnCandidate = candidate;
        blockInputUntilReleased = true;
        ResetReviewPose();
    }

    public void SetContinuousLocomotion(bool enabled, bool alignRunPhase = false)
    {
        if (CurrentMovement != MotionPilotMovement.Idle || System.Math.Abs(currentSpeed) >= 0.01f)
            throw new System.InvalidOperationException("Change locomotion profile only while stationary.");
        if (!enabled && alignRunPhase)
            throw new System.ArgumentException("Run phase alignment requires continuous locomotion.", nameof(alignRunPhase));
        continuousLocomotion = enabled;
        phaseAlignedLocomotion = alignRunPhase;
        usingBlendState = false;
        authorDemo.animator.SetFloat(LocomotionSpeedParameter, 0f);
    }

#if UNITY_EDITOR
    public void SetReviewLocomotionProfile(bool enabled, bool alignRunPhase)
    {
        if (!enabled && alignRunPhase)
            throw new System.ArgumentException("Run phase alignment requires continuous locomotion.", nameof(alignRunPhase));
        continuousLocomotion = enabled;
        phaseAlignedLocomotion = alignRunPhase;
        ResetReviewPose();
    }
#endif

    private void ResetReviewPose()
    {
        subject.SetPositionAndRotation(startPosition, startRotation);
        authorDemo.movement = SoldierMovement.NoMovement;
        authorDemo.animator.Play("Movement.None", movementLayer, 0f);
        CurrentMovement = MotionPilotMovement.Idle;
        currentSpeed = 0f;
        usingBlendState = false;
        authorDemo.animator.SetFloat(LocomotionSpeedParameter, 0f);
        combatAimInput = false;
        combatFireInput = false;
        combatReloadInput = false;
        combatGrenadeInput = false;
        authorDemo.animator.SetBool(AimParameter, false);
        authorDemo.animator.ResetTrigger(FireParameter);
        authorDemo.animator.ResetTrigger(ReloadParameter);
        authorDemo.animator.ResetTrigger(GrenadeParameter);
        authorDemo.animator.Play(CombatLayerName + ".Lowered", combatLayer, 0f);
#if UNITY_EDITOR
        reviewForward = 0;
        reviewTurn = 0;
        reviewRun = false;
        reviewSprint = false;
#endif
    }

    private static bool AnyPilotInputPressed()
    {
        return IsPressed(KeyCode.W, KeyCode.UpArrow) ||
            IsPressed(KeyCode.S, KeyCode.DownArrow) ||
            IsPressed(KeyCode.A, KeyCode.LeftArrow) ||
            IsPressed(KeyCode.D, KeyCode.RightArrow) ||
            Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ||
            Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
            Input.GetKey(KeyCode.Alpha1) || Input.GetKey(KeyCode.Alpha2) ||
            Input.GetKey(KeyCode.Alpha3) || Input.GetKey(KeyCode.Alpha4) ||
            Input.GetKey(KeyCode.R) || Input.GetKey(KeyCode.G) ||
            Input.GetKey(KeyCode.K) ||
            Input.GetMouseButton(0) || Input.GetMouseButton(1);
    }

    public static void PositionCamera(Camera camera, Transform subject, Vector3 localOffset)
    {
        camera.transform.position = subject.position + subject.rotation * localOffset;
        camera.transform.LookAt(subject.position + Vector3.up);
    }

    private static string StateName(MotionPilotMovement movement, MotionPilotTurnCandidate candidate)
    {
        switch (movement)
        {
            case MotionPilotMovement.Idle: return "None";
            case MotionPilotMovement.ForwardWalk: return "Walk";
            case MotionPilotMovement.ForwardRun: return "Run";
            case MotionPilotMovement.ForwardSprint: return "Sprint";
            case MotionPilotMovement.BackwardWalk: return "WalkBackward";
            case MotionPilotMovement.BackwardRun: return "RunBackward";
            case MotionPilotMovement.TurnLeft:
                return candidate == MotionPilotTurnCandidate.FixedRate ? "FixedTurnLeft" : "TurnLeft";
            case MotionPilotMovement.TurnRight:
                return candidate == MotionPilotTurnCandidate.FixedRate ? "FixedTurnRight" : "TurnRight";
            default: throw new System.ArgumentOutOfRangeException(nameof(movement));
        }
    }

    private static bool IsPressed(KeyCode primary, KeyCode secondary)
    {
        return Input.GetKey(primary) || Input.GetKey(secondary);
    }
}
