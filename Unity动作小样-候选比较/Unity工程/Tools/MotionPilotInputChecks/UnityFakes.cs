using System;
using System.Collections.Generic;

namespace UnityEngine
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DefaultExecutionOrderAttribute : Attribute
    {
        public DefaultExecutionOrderAttribute(int order) { }
    }

    public class MonoBehaviour
    {
        public bool enabled = true;
        public readonly GameObject gameObject = new GameObject();
        public T GetComponent<T>() where T : class { return gameObject.GetComponent<T>(); }
    }

    public sealed class GameObject
    {
        private readonly Dictionary<Type, object> components = new Dictionary<Type, object>();

        public T GetComponent<T>() where T : class
        {
            return components.TryGetValue(typeof(T), out object component) ? (T)component : null;
        }

        public T AddComponent<T>() where T : class, new()
        {
            T component = new T();
            components.Add(typeof(T), component);
            return component;
        }
    }

    public enum KeyCode
    {
        W, S, A, D, UpArrow, DownArrow, LeftArrow, RightArrow, LeftShift, RightShift,
        LeftControl, RightControl,
        Alpha1, Alpha2, Alpha3, Alpha4, R, G, K, Escape
    }
    public enum Space { World }

    public static class Input
    {
        private static readonly HashSet<KeyCode> keys = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> keysDown = new HashSet<KeyCode>();
        private static readonly HashSet<int> mouseButtons = new HashSet<int>();
        public static bool GetKey(KeyCode key) { return keys.Contains(key); }
        public static bool GetKeyDown(KeyCode key) { return keysDown.Contains(key); }
        public static bool GetMouseButton(int button) { return mouseButtons.Contains(button); }
        public static bool GetMouseButtonDown(int button) { return false; }
        public static void SetKeys(params KeyCode[] pressed)
        {
            keysDown.Clear();
            foreach (KeyCode key in pressed)
                if (!keys.Contains(key)) keysDown.Add(key);
            keys.Clear();
            foreach (KeyCode key in pressed) keys.Add(key);
        }
        public static void EndFrame() { keysDown.Clear(); }
        public static void SetMouseButtons(params int[] pressed)
        {
            mouseButtons.Clear();
            foreach (int button in pressed) mouseButtons.Add(button);
        }
    }

    public static class Application { public static bool isFocused = true; }
    public static class Time { public static float deltaTime = 1f; }
    public static class Mathf
    {
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static float Clamp(float value, float min, float max) { return Min(Max(value, min), max); }
    }

    public static class Debug
    {
        public static readonly List<string> warnings = new List<string>();
        public static void LogWarning(object message) { warnings.Add(message.ToString()); }
    }

    public sealed class AnimationClip
    {
        public bool humanMotion = true;
        public float length;
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 up { get { return new Vector3(0f, 1f, 0f); } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator *(Vector3 a, float b) { return new Vector3(a.x * b, a.y * b, a.z * b); }
    }

    public struct Quaternion
    {
        public float yaw;
        public static Vector3 operator *(Quaternion rotation, Vector3 point)
        {
            double radians = rotation.yaw * Math.PI / 180d;
            float sin = (float)Math.Sin(radians);
            float cos = (float)Math.Cos(radians);
            return new Vector3(point.x * cos + point.z * sin, point.y, -point.x * sin + point.z * cos);
        }
    }

    public sealed class Transform
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 lookAt;
        public KevinIglesias.SpineProxy[] spineProxies = { new KevinIglesias.SpineProxy() };
        public T[] GetComponentsInChildren<T>(bool includeInactive)
        {
            return typeof(T) == typeof(KevinIglesias.SpineProxy) ? (T[])(object)spineProxies : Array.Empty<T>();
        }
        public Vector3 forward { get { return rotation * new Vector3(0f, 0f, 1f); } }
        public void Rotate(Vector3 axis, float angle, Space space) { rotation.yaw += angle; }
        public void LookAt(Vector3 target) { lookAt = target; }
        public void SetPositionAndRotation(Vector3 newPosition, Quaternion newRotation)
        {
            position = newPosition;
            rotation = newRotation;
        }
    }

    public sealed class Camera { public readonly Transform transform = new Transform(); }

    public struct AnimatorStateInfo
    {
        public int shortNameHash;
    }

    public sealed class Animator
    {
        private readonly HashSet<int> states = new HashSet<int>();
        public bool isActiveAndEnabled = true;
        public readonly List<string> transitions = new List<string>();
        public readonly List<string> resets = new List<string>();
        public readonly List<string> triggers = new List<string>();
        public readonly Dictionary<string, bool> bools = new Dictionary<string, bool>();
        public readonly Dictionary<string, float> floats = new Dictionary<string, float>();
        public string combatState = "Lowered";
        public bool combatTransition;

        public Animator()
        {
            foreach (string state in new[]
            {
                "None", "Walk", "Run", "Sprint", "WalkBackward", "RunBackward",
                "FixedTurnLeft", "FixedTurnRight", "TurnLeft", "TurnRight",
                "LocomotionBlend", "LocomotionBlendAligned", "MotionPilotKneelOriginal", "MotionPilotKneelAgile"
            })
                states.Add(StringToHash("Movement." + state));
            foreach (string state in new[] { "Lowered", "Aiming", "Shooting", "Reloading", "ThrowGrenade" })
                states.Add(StringToHash("Motion Pilot Combat." + state));
        }

        public static int StringToHash(string state) { return StringComparer.Ordinal.GetHashCode(state); }
        public int GetLayerIndex(string layer)
        {
            return layer == "Movement" ? 2 : layer == "Motion Pilot Combat" ? 3 : -1;
        }
        public bool HasState(int layer, int state)
        {
            return (layer == 2 || layer == 3) && states.Contains(state);
        }
        public void RemoveState(string state) { states.Remove(StringToHash(state)); }
        public void ResetTrigger(string trigger) { resets.Add(trigger); }
        public void SetTrigger(string trigger) { triggers.Add(trigger); }
        public void SetBool(string parameter, bool value) { bools[parameter] = value; }
        public void SetFloat(string parameter, float value) { floats[parameter] = value; }
        public AnimatorStateInfo GetCurrentAnimatorStateInfo(int layer)
        {
            return new AnimatorStateInfo
            {
                shortNameHash = StringToHash(layer == 3 ? combatState : "None")
            };
        }
        public AnimatorStateInfo GetNextAnimatorStateInfo(int layer) { return GetCurrentAnimatorStateInfo(layer); }
        public bool IsInTransition(int layer) { return layer == 3 && combatTransition; }
        public void Play(string state, int layer, float normalizedTime) { }
        public void CrossFadeInFixedTime(string state, float seconds, int layer) { transitions.Add(state); }
        public void CrossFadeInFixedTime(string state, float seconds, int layer, float offset) { transitions.Add(state); }
    }
}

namespace KevinIglesias
{
    public enum SoldierWeapons { None, Rifle }
    public enum SoldierPosition { StandUp }
    public enum SoldierAction { Nothing }
    public enum SoldierMovement { NoMovement, Walk, Run }

    public sealed class SpineProxy { public bool enabled = true; }

    public sealed class HumanSoldierController
    {
        public UnityEngine.Animator animator;
        public SoldierWeapons equippedWeapon;
        public SoldierPosition position;
        public SoldierAction action;
        public SoldierMovement movement;
    }
}

public sealed class MotionPilotHud
{
    public MotionPilotPlayback playback;
}
