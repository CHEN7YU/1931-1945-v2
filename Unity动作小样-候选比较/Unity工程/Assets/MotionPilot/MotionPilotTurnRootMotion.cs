using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed class MotionPilotTurnRootMotion : MonoBehaviour
{
    private const float TransitionTurnSpeed = 90f;

    public MotionPilotPlayback playback;

    private Animator animator;
    private int movementLayer;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (playback == null)
            throw new System.InvalidOperationException("The root-turn pilot is missing its input driver.");
        movementLayer = animator.GetLayerIndex("Movement");
        if (movementLayer < 0)
            throw new System.InvalidOperationException("The root-turn pilot is missing its movement layer.");
    }

    private void OnAnimatorMove()
    {
        if (playback.TurnCandidate != MotionPilotTurnCandidate.Hybrid ||
            (playback.CurrentMovement != MotionPilotMovement.TurnLeft &&
             playback.CurrentMovement != MotionPilotMovement.TurnRight))
            return;

        int direction = playback.CurrentMovement == MotionPilotMovement.TurnRight ? 1 : -1;
        float deltaYaw = animator.IsInTransition(movementLayer) ?
            direction * TransitionTurnSpeed * Time.deltaTime :
            Mathf.DeltaAngle(0f, animator.deltaRotation.eulerAngles.y);
        transform.Rotate(Vector3.up, deltaYaw, Space.World);
    }
}
