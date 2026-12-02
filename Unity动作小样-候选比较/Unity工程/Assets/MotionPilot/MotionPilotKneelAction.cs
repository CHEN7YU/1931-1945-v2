using System;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public sealed class MotionPilotKneelAction : MonoBehaviour
{
    private const string SpeedParameter = "MotionPilotKneelSpeed";
    private const string AimParameter = "MotionPilotAim";
    private const string FireParameter = "MotionPilotFire";
    private const float OriginalSourceEnd = 5.1f;
    private const float AgileEntrySpeed = 2f;
    private const float AgileSlowStart = 0.9f;
    private const float AgileRamp = 0.15f;
    private const float AgileSlowSpeed = 0.1f;
    private const float AgileHold = 1.2f;
    private const float ReturnBlendLead = 0.4f;
    private const float ReturnBlendDuration = 0.8f;
    private const float EndMargin = 0.0001f;

    public MotionPilotPlayback playback;
    public Animator animator;
    public AnimationClip originalClip;
    public AnimationClip agileClip;

    private readonly System.Random random = new System.Random(
        unchecked(Environment.TickCount * 397 ^ Guid.NewGuid().GetHashCode()));
    private KevinIglesias.SpineProxy[] spineProxies;
    private bool[] spineProxyEnabled;
    private int movementLayer;
    private float elapsed;
    private double preciseElapsed;
    private float sourceEnd;
    private float sourceDuration;
    private double shotTime;
    private bool returnStarted;
    private bool fireScheduled;
    private bool firePending;
    private bool active;
    private bool animatorCleanupPending;

    public bool IsActive => active;
    public bool AimEnabled { get; private set; }
    public bool FirePending => firePending;
    public float Elapsed => elapsed;
    public int SelectedVariant { get; private set; } = -1;

    private void Start()
    {
        if (playback == null || animator == null || originalClip == null || agileClip == null ||
            !originalClip.humanMotion || !agileClip.humanMotion ||
            originalClip.length <= OriginalSourceEnd || agileClip.length <= EndMargin)
        {
            enabled = false;
            throw new InvalidOperationException("The kneel action is missing a valid pilot, clip or animator.");
        }

        movementLayer = animator.GetLayerIndex("Movement");
        if (movementLayer < 0 ||
            !animator.HasState(movementLayer, Animator.StringToHash("Movement.MotionPilotKneelOriginal")) ||
            !animator.HasState(movementLayer, Animator.StringToHash("Movement.MotionPilotKneelAgile")))
        {
            enabled = false;
            throw new InvalidOperationException(
                "The pilot controller is missing kneel action states. Rebuild the playable scene.");
        }

        spineProxies = playback.subject.GetComponentsInChildren<KevinIglesias.SpineProxy>(true);
        if (spineProxies.Length != 1)
        {
            enabled = false;
            throw new InvalidOperationException("The pilot must have exactly one spine proxy.");
        }
    }

    public bool TryStartRandom()
    {
        if (!enabled || active || !CleanAnimatorIfReady()) return false;

        SelectedVariant = random.Next(2);
        AnimationClip clip = SelectedVariant == 0 ? originalClip : agileClip;
        sourceEnd = SelectedVariant == 0 ? OriginalSourceEnd : clip.length;
        sourceDuration = SelectedVariant == 0 ? sourceEnd : AgileDuration(sourceEnd);
        shotTime = SelectedVariant == 0 ? 2.7d : 0.75d;
        elapsed = 0f;
        preciseElapsed = 0d;
        returnStarted = false;
        fireScheduled = false;
        firePending = false;
        AimEnabled = false;
        active = true;
        spineProxyEnabled = new bool[spineProxies.Length];
        for (int i = 0; i < spineProxies.Length; i++)
        {
            spineProxyEnabled[i] = spineProxies[i].enabled;
            spineProxies[i].enabled = false;
        }

        animator.ResetTrigger(FireParameter);
        animator.SetBool(AimParameter, false);
        animator.SetFloat(SpeedParameter, SelectedVariant == 0 ? 1f : AgileEntrySpeed);
        animator.CrossFadeInFixedTime(
            SelectedVariant == 0 ? "Movement.MotionPilotKneelOriginal" : "Movement.MotionPilotKneelAgile",
            0.1f, movementLayer, 0f);
        playback.OnKneelActionStarted();
        return true;
    }

    public void Advance(float deltaTime)
    {
        if (!active) return;
        if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));

        float previousElapsed = elapsed;
        preciseElapsed += deltaTime;
        elapsed = (float)preciseElapsed;
        float previousSourceTime = SourceTime(previousElapsed);
        float currentSourceTime = SourceTime(elapsed);
        float sourceSpeed = deltaTime > 0f ? (currentSourceTime - previousSourceTime) / deltaTime : 0f;
        animator.SetFloat(SpeedParameter, Mathf.Max(0f, sourceSpeed));
        AimEnabled = true;

        if (!fireScheduled && preciseElapsed >= shotTime)
        {
            fireScheduled = true;
            firePending = true;
        }

        if (!returnStarted && elapsed >= sourceDuration - ReturnBlendLead)
        {
            animator.CrossFadeInFixedTime("Movement.None", ReturnBlendDuration, movementLayer);
            returnStarted = true;
        }

        if (elapsed < sourceDuration - ReturnBlendLead + ReturnBlendDuration)
            return;

        active = false;
        AimEnabled = false;
        if (firePending)
        {
            Debug.LogWarning("The kneel action ended before its shot could be triggered.");
            firePending = false;
        }
        animator.SetFloat(SpeedParameter, 1f);
        RestoreSpineProxies();
    }

    private void OnDisable()
    {
        if (!active) return;
        active = false;
        AimEnabled = false;
        if (firePending)
            Debug.LogWarning("The kneel action was interrupted before its queued shot could be triggered.");
        firePending = false;
        RestoreSpineProxies();
        animatorCleanupPending = true;
        if (!CleanAnimatorIfReady())
            Debug.LogWarning("Kneel animator cleanup is deferred until the animator is active.");
    }

    private void OnEnable()
    {
        CleanAnimatorIfReady();
    }

    private void Update()
    {
        CleanAnimatorIfReady();
    }

    private bool CleanAnimatorIfReady()
    {
        if (!animatorCleanupPending) return true;
        if (animator == null || !animator.isActiveAndEnabled) return false;
        animator.ResetTrigger(FireParameter);
        animator.SetBool(AimParameter, false);
        animator.SetFloat(SpeedParameter, 1f);
        animator.CrossFadeInFixedTime("Movement.None", 0.1f, movementLayer);
        animatorCleanupPending = false;
        return true;
    }

    private void RestoreSpineProxies()
    {
        for (int i = 0; i < spineProxies.Length; i++)
            if (spineProxies[i] != null) spineProxies[i].enabled = spineProxyEnabled[i];
    }

    public bool ConsumeFire()
    {
        if (!firePending) return false;
        firePending = false;
        return true;
    }

    private float SourceTime(float time)
    {
        if (SelectedVariant == 0)
            return Mathf.Min(time, sourceEnd - EndMargin);
        return AgileSourceTime(time, sourceEnd);
    }

    private static float AgileDuration(float length)
    {
        float entryDuration = AgileSlowStart / AgileEntrySpeed;
        float downAdvance = AgileRamp * (AgileEntrySpeed + AgileSlowSpeed) * 0.5f;
        float upAdvance = AgileRamp * (AgileSlowSpeed + 1f) * 0.5f;
        float remainder = length - AgileSlowStart - downAdvance - AgileHold * AgileSlowSpeed - upAdvance;
        return entryDuration + AgileRamp * 2f + AgileHold + remainder;
    }

    private static float AgileSourceTime(float time, float end)
    {
        float entryDuration = AgileSlowStart / AgileEntrySpeed;
        float downAdvance = AgileRamp * (AgileEntrySpeed + AgileSlowSpeed) * 0.5f;
        float upAdvance = AgileRamp * (AgileSlowSpeed + 1f) * 0.5f;
        if (time <= entryDuration)
            return Mathf.Clamp(time * AgileEntrySpeed, 0f, end - EndMargin);

        float elapsed = time - entryDuration;
        if (elapsed < AgileRamp)
        {
            float phase = elapsed / AgileRamp;
            float eased = phase * phase * phase * (1f - 0.5f * phase);
            return AgileSlowStart + AgileRamp *
                (AgileEntrySpeed * phase - (AgileEntrySpeed - AgileSlowSpeed) * eased);
        }

        elapsed -= AgileRamp;
        float source = AgileSlowStart + downAdvance;
        if (elapsed < AgileHold)
            return source + elapsed * AgileSlowSpeed;

        elapsed -= AgileHold;
        source += AgileHold * AgileSlowSpeed;
        if (elapsed < AgileRamp)
        {
            float phase = elapsed / AgileRamp;
            float eased = phase * phase * phase * (1f - 0.5f * phase);
            return source + AgileRamp *
                (AgileSlowSpeed * phase + (1f - AgileSlowSpeed) * eased);
        }

        return Mathf.Min(source + upAdvance + elapsed - AgileRamp, end - EndMargin);
    }
}
