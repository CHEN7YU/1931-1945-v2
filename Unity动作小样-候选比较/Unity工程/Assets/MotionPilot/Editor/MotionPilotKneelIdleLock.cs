using System;
using UnityEngine;

public static class MotionPilotKneelIdleLock
{
    [DefaultExecutionOrder(900)]
    private sealed class Runner : MonoBehaviour
    {
        private MotionPilotKneelAction action;
        private Animator animator;
        private int layer;
        private int state;

        public void Initialize(MotionPilotKneelAction target)
        {
            action = target;
            animator = action.animator;
            layer = animator.GetLayerIndex("Idles");
            state = Animator.StringToHash("Idles.Military Idle");
            if (layer < 0 || !animator.HasState(layer, state))
                throw new InvalidOperationException("The diagnostic idle state is missing.");
        }

        private void Update()
        {
            if (action.IsActive) animator.Play(state, layer, 0.3f);
        }
    }

    public static void AddIfRequested(MotionPilotKneelAction action)
    {
        string setting = Environment.GetEnvironmentVariable("MOTION_KNEEL_LOCK_IDLE");
        if (!string.IsNullOrEmpty(setting) && setting != "0" && setting != "1")
            throw new InvalidOperationException("The diagnostic idle-lock setting must be 0 or 1.");
        if (setting == "1")
            action.animator.gameObject.AddComponent<Runner>().Initialize(action);
    }
}
