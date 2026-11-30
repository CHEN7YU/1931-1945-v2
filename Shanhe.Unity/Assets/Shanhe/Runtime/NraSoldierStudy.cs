using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Shanhe.Prototype
{
    public sealed class NraSoldierStudy : MonoBehaviour
    {
        private const float PatrolAcceleration = 8;
        private WarehouseStreetStudy street;
        private Vector3 origin;
        private int viewpoint;
        private int direction = 1;
        private float patrolSpeed;
        private bool aimFraming;
        private GUIStyle label;
        private GUIStyle button;
        public const int ReviewViewCount = 6;
        public NraRifleman Soldier { get; private set; }
        public bool IsReady => Soldier != null && Soldier.IsReady;

        private IEnumerator Start()
        {
            street = GetComponent<WarehouseStreetStudy>();
            if (street == null) throw new InvalidOperationException("The rifleman study needs the warehouse street lighting and terrain.");
            while (!street.IsReady && street.FatalError == null) yield return null;
            if (street.FatalError != null) yield break;
            GameObject prefab = Resources.Load<GameObject>("Characters/NraRifleman");
            if (prefab == null) throw new InvalidOperationException("Prepare the licensed 1937 rifleman prefab before opening the soldier study.");
            origin = new Vector3(2.05f, PrototypeArt.StreetHeight(2.05f, -3.6f) + 0.005f, -3.6f);
            GameObject instance = Instantiate(prefab, origin, Quaternion.Euler(0, 180, 0), transform);
            Soldier = instance.GetComponent<NraRifleman>();
            Soldier.Initialize(GetComponent<PrototypeArt>());
            ShowViewpoint(0);
        }

        private void Update()
        {
            if (!IsReady || street.FatalError != null) return;
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.f4Key.wasPressedThisFrame)
                SetMotion((RiflemanMotion)(((int)Soldier.Motion + 1) % 3));
            if (keys != null && keys.f5Key.wasPressedThisFrame) ShowViewpoint((viewpoint + 1) % ReviewViewCount);
            if (keys != null && keys.f6Key.wasPressedThisFrame) SetAiming(!Soldier.IsAiming);
            if (Soldier.Motion == RiflemanMotion.Idle || Soldier.TravelSpeed <= 0 || !Application.isFocused ||
                (viewpoint != 0 && street.ReferenceView)) return;
            MovePatrol(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (IsReady && street.ReferenceView && viewpoint >= 3 && (Soldier.AimBlend > 0 || aimFraming))
                UpdateReviewCamera();
        }

        public void MovePatrol(float seconds)
        {
            if (!IsReady) throw new InvalidOperationException("The rifleman study is not ready.");
            if (seconds <= 0 || float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (Soldier.Motion == RiflemanMotion.Idle) return;
            if (viewpoint != 0 && street.ReferenceView) return;
            if (Soldier.IsTurning) return;
            Vector3 destination = origin + Vector3.right * (direction > 0 ? 1.8f : -1.8f);
            Quaternion heading = Quaternion.LookRotation(Vector3.right * direction);
            if (Soldier.TravelSpeed <= 0 || Quaternion.Angle(Soldier.transform.rotation, heading) > 0.1f)
            {
                patrolSpeed = 0;
                Soldier.Animator.SetFloat("Speed", 0);
                Soldier.SetLocomotionDirection(Vector3.zero);
                if (Soldier.TravelSpeed > 0)
                    Soldier.BeginTurn(heading, preferLeft: direction > 0);
                return;
            }
            float distance = Mathf.Abs(destination.x - Soldier.transform.position.x);
            // Include this frame's travel in the stopping distance instead of asymptotically crawling to the endpoint.
            float halfVelocityStep = PatrolAcceleration * seconds * 0.5f;
            float stoppingSpeed = Mathf.Sqrt(2 * PatrolAcceleration * distance + halfVelocityStep * halfVelocityStep) - halfVelocityStep;
            float targetSpeed = Mathf.Min(Soldier.TravelSpeed, stoppingSpeed);
            patrolSpeed = Mathf.MoveTowards(patrolSpeed, targetSpeed, seconds * PatrolAcceleration);
            Vector3 previousPosition = Soldier.transform.position;
            float step = Mathf.Min(distance, patrolSpeed * seconds);
            Soldier.transform.position = Vector3.MoveTowards(Soldier.transform.position, destination, step);
            float actualSpeed = step / seconds;
            Soldier.SetLocomotionDirection((Soldier.transform.position - previousPosition) / seconds);
            Soldier.Animator.SetFloat("Speed", actualSpeed <= NraRifleman.WalkingSpeed ? actualSpeed / NraRifleman.WalkingSpeed :
                1 + (actualSpeed - NraRifleman.WalkingSpeed) / (NraRifleman.JoggingSpeed - NraRifleman.WalkingSpeed));
            if (distance - step < 0.00001f)
            {
                direction = -direction;
                patrolSpeed = 0;
            }
            Vector3 p = Soldier.transform.position;
            p.y = PrototypeArt.StreetHeight(p.x, p.z) + 0.005f;
            Soldier.transform.position = p;
        }

        public void SetMotion(RiflemanMotion motion)
        {
            if (!IsReady) throw new InvalidOperationException("The rifleman study is not ready.");
            Soldier.SetMotion(motion);
            ResetPosition();
        }

        public void SetAiming(bool aiming)
        {
            if (!IsReady) throw new InvalidOperationException("The rifleman study is not ready.");
            Soldier.SetAiming(aiming);
            if (aiming) ResetPosition();
        }

        private void ResetPosition()
        {
            Soldier.transform.SetPositionAndRotation(origin, Quaternion.Euler(0, 180, 0));
            direction = 1;
            patrolSpeed = 0;
            Soldier.SetMotion(Soldier.Motion);
        }

        public void ShowViewpoint(int index)
        {
            if (index < 0 || index >= ReviewViewCount) throw new ArgumentOutOfRangeException(nameof(index));
            viewpoint = index;
            ResetPosition();
            UpdateReviewCamera();
        }

        private void UpdateReviewCamera()
        {
            aimFraming = viewpoint >= 3 && Soldier.AimBlend > 0;
            if (aimFraming)
            {
                Transform root = Soldier.transform;
                Vector3 target = (Soldier.RightGrip + Soldier.LeftGrip) * 0.5f + root.up * 0.035f;
                Vector3 offset = viewpoint == 3 ? new Vector3(0.8f, 0.22f, 1.5f) :
                    viewpoint == 4 ? new Vector3(-1.1f, 0.22f, 0.9f) : new Vector3(0.9f, 0.22f, -0.75f);
                street.ShowStudyView(target + root.TransformDirection(offset), target);
                return;
            }
            if (viewpoint == 0) street.ShowStudyView(origin + new Vector3(1.7f, 1.4f, -6.2f), origin + Vector3.up);
            else if (viewpoint == 1) street.ShowStudyView(origin + new Vector3(0.5f, 1.65f, -1.03f), origin + new Vector3(0, 1.52f, 0));
            else if (viewpoint == 2) street.ShowStudyView(origin + new Vector3(1.7f, 1.43f, 2.8f), origin + Vector3.up);
            else if (viewpoint == 3) street.ShowStudyView(origin + new Vector3(0.5f, 1.27f, -1.45f), origin + new Vector3(0.12f, 1.15f, -0.28f));
            else if (viewpoint == 4) street.ShowStudyView(origin + new Vector3(-0.62f, 1.33f, -0.55f), origin + new Vector3(-0.12f, 1.22f, -0.23f));
            else street.ShowStudyView(origin + new Vector3(0.65f, 1.37f, -0.34f), origin + new Vector3(0.18f, 1.26f, -0.20f));
        }

        private void OnGUI()
        {
            if (!IsReady) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
                label.normal.textColor = Color.white;
                button = new GUIStyle(GUI.skin.button) { fontSize = 17 };
            }
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Clamp(Screen.height / 900f, 1, 1.8f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            GUILayout.BeginArea(new Rect(16, 16, 400, 180), GUI.skin.box);
            GUILayout.Label("1937 SHANGHAI / NRA 88th Division\n" +
                "524th Regiment / uniform and motion study\n" +
                "Not a certified historical reconstruction\n" +
                "F4 motion | F5 views | F2 walk around\n" +
                "F6 shoulder / lower (study only, no firing)", label);
            GUILayout.BeginHorizontal();
            foreach (RiflemanMotion motion in Enum.GetValues(typeof(RiflemanMotion)))
                if (GUILayout.Button(motion.ToString(), button, GUILayout.Height(32))) SetMotion(motion);
            if (GUILayout.Button(Soldier.IsAiming ? "Lower" : "Shoulder", button, GUILayout.Height(32)))
                SetAiming(!Soldier.IsAiming);
            if (GUILayout.Button("Camera", button, GUILayout.Height(32)))
                ShowViewpoint((viewpoint + 1) % ReviewViewCount);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            GUI.matrix = previous;
        }
    }
}
