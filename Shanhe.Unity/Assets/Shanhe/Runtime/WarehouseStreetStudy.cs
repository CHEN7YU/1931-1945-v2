using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Shanhe.Prototype
{
    public sealed class WarehouseStreetStudy : MonoBehaviour
    {
        public static readonly Vector3 ReferencePosition = new Vector3(-7.1f, 1.72f, -9.2f);
        private static readonly Quaternion ReferenceRotation = Quaternion.LookRotation(new Vector3(4.2f, 2.15f, 9.8f) - ReferencePosition);
        private Camera view;
        private bool paused = true;
        private bool neutralRequired = true;
        private float yaw;
        private float pitch;
        private float verticalSpeed;
        private int reviewViewpoint;
        private GUIStyle label;
        private GUIStyle button;
        public CharacterController Walker { get; private set; }
        public bool IsReady { get; private set; }
        public bool ReferenceView { get; private set; } = true;
        public string FatalError { get; private set; }

        private void OnEnable() => Application.logMessageReceived += OnLog;

        private void Start()
        {
            Application.targetFrameRate = 60;
            Time.timeScale = 1;
            var art = gameObject.AddComponent<PrototypeArt>();
            art.Initialize();
            var geometry = new GameObject("Street structures and collision");
            geometry.transform.SetParent(transform, false);
            art.BuildStreet(geometry.transform);
            Physics.SyncTransforms();
            var person = new GameObject("Street visitor");
            person.transform.SetParent(transform, false);
            person.transform.position = new Vector3(ReferencePosition.x,
                PrototypeArt.StreetHeight(ReferencePosition.x, ReferencePosition.z) + 0.05f, ReferencePosition.z);
            Walker = person.AddComponent<CharacterController>();
            Walker.height = 1.76f;
            Walker.radius = 0.28f;
            Walker.center = Vector3.up * 0.88f;
            Walker.stepOffset = 0.25f;
            Walker.skinWidth = 0.025f;
            Walker.minMoveDistance = 0;
            Walker.slopeLimit = 45;
            yaw = ReferenceRotation.eulerAngles.y;
            pitch = ReferenceRotation.eulerAngles.x;
            if (pitch > 180) pitch -= 360;
            person.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var cameraObject = new GameObject("Street camera");
            cameraObject.transform.SetParent(transform, false);
            view = cameraObject.AddComponent<Camera>();
            view.tag = "MainCamera";
            view.fieldOfView = 60;
            view.nearClipPlane = 0.06f;
            view.farClipPlane = 160;
            cameraObject.AddComponent<AudioListener>();
            var sunObject = new GameObject("Street daylight");
            sunObject.transform.SetParent(transform, false);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            art.LightWorld(view, sun);
            art.LightStreet(sun);
            IsReady = true;
            SetReferenceView(true);
            Physics.SyncTransforms();
        }

        private void Update()
        {
            if (!IsReady || FatalError != null) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys == null || mouse == null) { Pause(); return; }
            if (keys.f2Key.wasPressedThisFrame) { SetReferenceView(!ReferenceView); return; }
            if (keys.f3Key.wasPressedThisFrame) { NextViewpoint(); return; }
            if (keys.escapeKey.wasPressedThisFrame) { Pause(); return; }
            if (paused || ReferenceView) return;
            if (Cursor.lockState != CursorLockMode.Locked) { Pause(); return; }
            if (neutralRequired)
            {
                if (!mouse.leftButton.isPressed && !keys.wKey.isPressed && !keys.aKey.isPressed &&
                    !keys.sKey.isPressed && !keys.dKey.isPressed) neutralRequired = false;
                return;
            }
            Vector2 look = mouse.delta.ReadValue() * 0.095f;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -75, 75);
            Walker.transform.rotation = Quaternion.Euler(0, yaw, 0);
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            Vector3 direction = Walker.transform.forward * ((keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0)) +
                Walker.transform.right * ((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0));
            MoveWalker(direction.normalized * (keys.leftShiftKey.isPressed ? 1.5f : 1), Time.deltaTime);
        }

        public void MoveWalker(Vector3 direction, float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!IsReady || Walker == null) return;
            direction.y = 0;
            float speed = Mathf.Min(direction.magnitude, 1.5f) * 2.4f;
            if (Walker.isGrounded && verticalSpeed < 0) verticalSpeed = -2;
            verticalSpeed -= 16 * seconds;
            Walker.Move((direction.normalized * speed + Vector3.up * verticalSpeed) * seconds);
        }

        public void SetReferenceView(bool enabled)
        {
            ReferenceView = enabled;
            view.fieldOfView = 60;
            if (enabled)
            {
                reviewViewpoint = 0;
                view.transform.SetParent(transform, false);
                view.transform.SetPositionAndRotation(ReferencePosition, ReferenceRotation);
                Pause();
            }
            else
            {
                view.transform.SetParent(Walker.transform, false);
                view.transform.localPosition = Vector3.up * 1.65f;
                view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
                paused = false;
                neutralRequired = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public void NextViewpoint()
        {
            int next = (reviewViewpoint + 1) % 5;
            SetReferenceView(true);
            reviewViewpoint = next;
            if (next == 1)
                view.transform.SetPositionAndRotation(new Vector3(5.25f, 1.65f, -2.2f),
                    Quaternion.LookRotation(new Vector3(0, -0.02f, 1)));
            else if (next == 2)
                view.transform.SetPositionAndRotation(new Vector3(2.1f, 1.65f, 7.6f),
                    Quaternion.LookRotation(new Vector3(7.9f, 1.45f, -5.2f)));
            else if (next == 3)
                view.transform.SetPositionAndRotation(new Vector3(-3.4f, 1.67f, -3.3f),
                    Quaternion.LookRotation(new Vector3(-5.45f, 0.45f, 4)));
            else if (next == 4)
                view.transform.SetPositionAndRotation(new Vector3(7.5f, 1.6f, -6.8f),
                    Quaternion.LookRotation(new Vector3(4.7f, -0.5f, 4.7f)));
        }

        public void ShowStudyView(Vector3 position, Vector3 target)
        {
            SetReferenceView(true);
            view.fieldOfView = 45;
            view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        }

        private void Pause()
        {
            paused = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnApplicationFocus(bool focused) { if (!focused) Pause(); }

        private void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
                label.normal.textColor = Color.white;
                button = new GUIStyle(GUI.skin.button) { fontSize = 17 };
            }
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Clamp(Screen.height / 900f, 1, 1.8f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUILayout.BeginArea(new Rect(16, Screen.height / scale - 108, Mathf.Min(920, Screen.width / scale - 32), 98), GUI.skin.box);
            GUILayout.Label(FatalError != null ? "STREET ERROR: " + FatalError :
                !IsReady ? "Building the street..." :
                "WAREHOUSE STREET / environment study, not a finished game\n" +
                "WASD move | Mouse look | Shift faster | F2 walk/view | F3 views | Esc unlock", label);
            if (IsReady && FatalError == null && (paused || ReferenceView))
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Walk / capture mouse", button, GUILayout.Height(32))) SetReferenceView(false);
                if (GUILayout.Button("Reference viewpoint", button, GUILayout.Height(32))) SetReferenceView(true);
                if (GUILayout.Button("Next viewpoint", button, GUILayout.Height(32))) NextViewpoint();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private void OnLog(string condition, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            FatalError = condition;
            Pause();
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
