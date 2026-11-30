using KevinIglesias;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public sealed class MotionPilotPlayback : MonoBehaviour
{
    private const float MovingTurnSpeed = 120f;

    public HumanSoldierController authorDemo;
    public Transform subject;
    public Camera frontCamera;
    public Camera sideCamera;

    private int movementLayer;
    public MotionPilotMovement CurrentMovement { get; private set; }

#if UNITY_EDITOR
    private int reviewForward;
    private int reviewTurn;
    private bool reviewRun;
    private bool reviewInputOverride;
#endif

    private void Start()
    {
        if (authorDemo == null || authorDemo.animator == null || subject == null ||
            frontCamera == null || sideCamera == null)
        {
            enabled = false;
            throw new System.InvalidOperationException("Motion pilot scene references are missing.");
        }

        movementLayer = authorDemo.animator.GetLayerIndex("Movement");
        if (movementLayer < 0)
        {
            enabled = false;
            throw new System.InvalidOperationException("The author controller has no Movement layer.");
        }
        foreach (MotionPilotMovement movement in System.Enum.GetValues(typeof(MotionPilotMovement)))
        {
            string path = "Movement." + StateName(movement);
            if (authorDemo.animator.HasState(movementLayer, Animator.StringToHash(path))) continue;
            enabled = false;
            throw new System.InvalidOperationException(
                "The pilot controller is missing " + path + ". Use Tools > Motion Pilot > Rebuild playable scene.");
        }

        MotionPilotHud hud = GetComponent<MotionPilotHud>();
        if (hud == null) hud = gameObject.AddComponent<MotionPilotHud>();
        hud.playback = this;
        authorDemo.equippedWeapon = SoldierWeapons.Rifle;
        authorDemo.position = SoldierPosition.StandUp;
        authorDemo.action = SoldierAction.Nothing;
        authorDemo.movement = SoldierMovement.NoMovement;
        CurrentMovement = MotionPilotMovement.Idle;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        int forward = 0;
        int turn = 0;
        bool run = false;
#if UNITY_EDITOR
        if (reviewInputOverride)
        {
            forward = reviewForward;
            turn = reviewTurn;
            run = reviewRun;
        }
        else
#endif
        {
            if (Application.isFocused)
            {
#if !UNITY_EDITOR
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Application.Quit();
                    return;
                }
#endif
                forward = MotionPilotInput.Axis(
                    IsPressed(KeyCode.W, KeyCode.UpArrow), IsPressed(KeyCode.S, KeyCode.DownArrow));
                turn = MotionPilotInput.Axis(
                    IsPressed(KeyCode.D, KeyCode.RightArrow), IsPressed(KeyCode.A, KeyCode.LeftArrow));
                run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            }
        }

        MotionPilotMovement movement = MotionPilotInput.Movement(forward, turn, run);
        if (forward != 0)
            subject.Rotate(Vector3.up, turn * MovingTurnSpeed * deltaTime, Space.World);
        SoldierMovement authorMovement = movement == MotionPilotMovement.ForwardWalk ? SoldierMovement.Walk :
            movement == MotionPilotMovement.ForwardRun ? SoldierMovement.Run : SoldierMovement.NoMovement;
        if (movement != CurrentMovement)
        {
            authorDemo.animator.ResetTrigger(authorDemo.movement.ToString());
            authorDemo.animator.ResetTrigger(authorMovement.ToString());
            authorDemo.animator.CrossFadeInFixedTime("Movement." + StateName(movement), 0.1f, movementLayer);
            CurrentMovement = movement;
        }
        authorDemo.movement = authorMovement;
        subject.position += subject.forward * (MotionPilotInput.SignedSpeed(movement) * deltaTime);
    }

    private void LateUpdate()
    {
        PositionCamera(frontCamera, subject, new Vector3(3f, 2f, -4f));
        PositionCamera(sideCamera, subject, new Vector3(-4.5f, 1.65f, 0f));
    }

#if UNITY_EDITOR
    public void SetReviewInput(int forward, int turn, bool run)
    {
        if (forward < -1 || forward > 1)
            throw new System.ArgumentOutOfRangeException(nameof(forward));
        if (turn < -1 || turn > 1)
            throw new System.ArgumentOutOfRangeException(nameof(turn));
        reviewInputOverride = true;
        reviewForward = forward;
        reviewTurn = turn;
        reviewRun = run;
    }
#endif

    public static void PositionCamera(Camera camera, Transform subject, Vector3 localOffset)
    {
        camera.transform.position = subject.position + subject.rotation * localOffset;
        camera.transform.LookAt(subject.position + Vector3.up);
    }

    private static string StateName(MotionPilotMovement movement)
    {
        switch (movement)
        {
            case MotionPilotMovement.Idle: return "None";
            case MotionPilotMovement.ForwardWalk: return "Walk";
            case MotionPilotMovement.ForwardRun: return "Run";
            case MotionPilotMovement.BackwardWalk: return "WalkBackward";
            case MotionPilotMovement.BackwardRun: return "RunBackward";
            case MotionPilotMovement.TurnLeft: return "TurnLeft";
            case MotionPilotMovement.TurnRight: return "TurnRight";
            default: throw new System.ArgumentOutOfRangeException(nameof(movement));
        }
    }

    private static bool IsPressed(KeyCode primary, KeyCode secondary)
    {
        return Input.GetKey(primary) || Input.GetKey(secondary);
    }
}
