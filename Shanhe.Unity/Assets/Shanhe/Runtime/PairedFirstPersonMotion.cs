using System;
using System.Linq;
using UnityEngine;

namespace Shanhe.Prototype
{
    public enum PairedFirstPersonAction { Idle, Shot, Reload, ReloadEmpty }

    public sealed class PairedFirstPersonMotion : MonoBehaviour
    {
        [SerializeField] private Animator rig;
        [SerializeField] private Transform cameraAnchor;
        [SerializeField] private AnimationClip idle, shot, reload, emptyReload;
        private Transform historicalRifle, historicalCarrier;
        private Vector3 historicalPosition;
        private Quaternion historicalRotation;
        private Transform operatingShoulder, operatingUpper, operatingLower, operatingHand, operatingControl;
        private Vector3 authoredHandPosition, authoredElbowPosition;
        private Quaternion authoredHandRotation;
        private Quaternion authoredShoulderRotation;

        public Transform CameraAnchor => cameraAnchor;

        public Transform RegisterHistoricalRifle(PrototypeArt art, float foregroundDistance = 0)
        {
            if (art == null) throw new ArgumentNullException(nameof(art));
            if (float.IsNaN(foregroundDistance) || float.IsInfinity(foregroundDistance) ||
                foregroundDistance < 0 || foregroundDistance > 0.5f)
                throw new ArgumentOutOfRangeException(nameof(foregroundDistance));
            if (cameraAnchor == null || !cameraAnchor.IsChildOf(transform))
                throw new InvalidOperationException("Historical framing requires the candidate's own view anchor.");
            Transform[] nodes = GetComponentsInChildren<Transform>(true);
            Transform carrier = nodes.Single(node => node.name == "Body_057");
            Renderer trigger = GetComponentsInChildren<Renderer>()
                .Single(renderer => renderer.name == "trigger_sniper_0");
            SkinnedMeshRenderer arms = GetComponentsInChildren<SkinnedMeshRenderer>()
                .Single(renderer => renderer.sharedMesh.name == "arms_arms_0");
            operatingUpper = nodes.Single(node => node.name == "UpArm_R_09");
            operatingShoulder = nodes.Single(node => node.name == "Arm_R_08");
            operatingLower = nodes.Single(node => node.name == "Forearm_R_010");
            operatingHand = nodes.Single(node => node.name == "Hand_R_037");
            operatingControl = nodes.Single(node => node.name == "IK_Hand_Cntrl_R_036");
            if (!operatingUpper.IsChildOf(operatingShoulder) || !operatingLower.IsChildOf(operatingUpper) ||
                !operatingHand.IsChildOf(operatingControl) ||
                operatingControl.IsChildOf(operatingUpper) || operatingUpper.IsChildOf(operatingControl))
                throw new InvalidOperationException("The historical candidate requires its original independent wrist-control hierarchy.");
            if (GetComponentInChildren<ServiceRifleAction>() != null)
                throw new InvalidOperationException("Register the historical rifle only once.");
            Transform rifle = art.CreateServiceRifle(transform);
            rifle.rotation = cameraAnchor.rotation;
            // Trigger reference plus measured stock-fit offset; retain the authored arm pose.
            rifle.position = trigger.bounds.center - rifle.rotation * new Vector3(0, -0.043f, -0.101f) +
                rifle.rotation * new Vector3(-0.007f, -0.005f, 0);
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
            {
                if (renderer.transform.IsChildOf(rifle)) continue;
                if (renderer != arms) renderer.enabled = false;
            }
            foreach (Transform part in rifle.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 9;
            historicalRifle = rifle;
            historicalCarrier = carrier;
            historicalPosition = Quaternion.Inverse(carrier.rotation) * (rifle.position - carrier.position);
            historicalRotation = Quaternion.Inverse(carrier.rotation) * rifle.rotation;
            // Move the whole viewmodel away from the lens without scaling it or moving the view origin.
            Vector3 foregroundOffset = cameraAnchor.forward * foregroundDistance;
            cameraAnchor.position -= foregroundOffset;
            transform.position += foregroundOffset;
            CacheAuthoredHand();
            return rifle;
        }

        public void CorrectOperatingContact(Vector3 sourceContact, Vector3 targetContact)
        {
            if (historicalRifle == null)
                throw new InvalidOperationException("Register the historical rig before correcting operating contact.");
            Vector3 target = operatingHand.position + targetContact - sourceContact;
            float displacement = Vector3.Distance(target, authoredHandPosition);
            if (float.IsNaN(displacement) || float.IsInfinity(displacement) || displacement > 0.03f)
                throw new ArgumentOutOfRangeException(nameof(targetContact), "Contact correction exceeds the 30mm authored-pose bound.");
            Quaternion shoulderRotation = operatingShoulder.rotation;
            Quaternion upperRotation = operatingUpper.rotation, lowerRotation = operatingLower.rotation;
            Vector3 controlPosition = operatingControl.position;
            float first = Vector3.Distance(operatingUpper.position, operatingLower.position);
            float second = Vector3.Distance(operatingLower.position, operatingHand.position);
            float reach = first + second - 0.0001f;
            float minimumReach = Mathf.Abs(first - second) + 0.0001f;
            Vector3 shoulder = operatingShoulder.position;
            float requestedReach = Vector3.Distance(target, operatingUpper.position);
            if (requestedReach > reach || requestedReach < minimumReach)
            {
                Vector3 clavicle = operatingUpper.position - shoulder;
                Vector3 direction = requestedReach < minimumReach ? shoulder - target : target - shoulder;
                Quaternion toward = Quaternion.FromToRotation(clavicle, direction) * shoulderRotation;
                Quaternion maximum = Quaternion.RotateTowards(authoredShoulderRotation, toward, 8);
                float ReachAt(Quaternion rotation) =>
                    Vector3.Distance(target, shoulder + rotation * Quaternion.Inverse(shoulderRotation) * clavicle);
                bool CanReach(Quaternion rotation)
                {
                    float distance = ReachAt(rotation);
                    return distance >= minimumReach && distance <= reach;
                }
                if (!CanReach(maximum))
                    throw new InvalidOperationException("The operating target exceeds the 8-degree clavicle and fixed-length arm reach.");
                float low = 0, high = 1;
                for (int iteration = 0; iteration < 20; iteration++)
                {
                    float middle = (low + high) * 0.5f;
                    if (!CanReach(Quaternion.Slerp(shoulderRotation, maximum, middle))) low = middle;
                    else high = middle;
                }
                Quaternion corrected = Quaternion.Slerp(shoulderRotation, maximum, high);
                Quaternion turn = corrected * Quaternion.Inverse(shoulderRotation);
                Vector3 carriedHand = shoulder + turn * (operatingHand.position - shoulder);
                operatingShoulder.rotation = corrected;
                operatingControl.position += carriedHand - operatingHand.position;
            }
            Vector3 hint = shoulder + operatingShoulder.rotation * Quaternion.Inverse(authoredShoulderRotation) *
                (authoredElbowPosition - shoulder);
            float firstLength = Vector3.Distance(operatingUpper.position, operatingLower.position);
            float secondLength = Vector3.Distance(operatingLower.position, operatingHand.position);
            float targetDistance = Vector3.Distance(target, operatingUpper.position);
            Vector3 wrist = RifleArmIK.Solve(operatingUpper, operatingLower, operatingHand, target, hint,
                extensionMargin: 0.0001f, independentHand: true);
            if (Vector3.Distance(wrist, target) > 0.001f)
            {
                operatingShoulder.rotation = shoulderRotation;
                operatingUpper.rotation = upperRotation;
                operatingLower.rotation = lowerRotation;
                operatingControl.position = controlPosition;
                throw new InvalidOperationException($"The operating target is not reachable without changing bone lengths: " +
                    $"target {targetDistance:F6}m, segments {firstLength:F6}/{secondLength:F6}m, residual {Vector3.Distance(wrist, target):F6}m.");
            }
            operatingControl.position += wrist - operatingHand.position;
            operatingHand.rotation = authoredHandRotation;
        }

        private void CacheAuthoredHand()
        {
            authoredHandPosition = operatingHand.position;
            authoredElbowPosition = operatingLower.position;
            authoredHandRotation = operatingHand.rotation;
            authoredShoulderRotation = operatingShoulder.rotation;
        }

        public void Configure(Animator animator, Transform anchor, AnimationClip idleClip, AnimationClip shotClip,
            AnimationClip reloadClip, AnimationClip emptyClip)
        {
            if (animator == null || anchor == null || idleClip == null || shotClip == null ||
                reloadClip == null || emptyClip == null)
                throw new ArgumentException("The paired viewmodel requires its original rig, camera anchor and four clips.");
            rig = animator;
            cameraAnchor = anchor;
            idle = idleClip;
            shot = shotClip;
            reload = reloadClip;
            emptyReload = emptyClip;
        }

        public float Duration(PairedFirstPersonAction action)
        {
            return action switch
            {
                PairedFirstPersonAction.Idle => idle.length,
                PairedFirstPersonAction.Shot => shot.length,
                PairedFirstPersonAction.Reload => reload.length,
                PairedFirstPersonAction.ReloadEmpty => emptyReload.length,
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            };
        }

        public void Sample(PairedFirstPersonAction action, float normalizedTime)
        {
            if (historicalRifle != null && action != PairedFirstPersonAction.Idle)
                throw new InvalidOperationException("Historical registration currently supports idle only; bolt and clip contacts are not adapted.");
            if (rig == null || cameraAnchor == null || rig.runtimeAnimatorController == null)
                throw new InvalidOperationException("Prepare the original paired rig and controller before sampling.");
            if (float.IsNaN(normalizedTime) || float.IsInfinity(normalizedTime) || normalizedTime < 0 || normalizedTime > 1)
                throw new ArgumentOutOfRangeException(nameof(normalizedTime));
            rig.enabled = true;
            rig.applyRootMotion = false;
            rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig.speed = 0;
            if (!rig.isInitialized)
            {
                rig.Rebind();
                rig.Update(0);
            }
            int state = Animator.StringToHash("Base Layer." + action);
            if (!rig.HasState(0, state)) throw new InvalidOperationException("The paired rig is missing " + action);
            rig.Play(state, 0, normalizedTime);
            rig.Update(0);
            if (historicalRifle != null)
            {
                // Carry the rigid weapon pose without inheriting animated bone scale.
                historicalRifle.SetPositionAndRotation(historicalCarrier.position + historicalCarrier.rotation * historicalPosition,
                    historicalCarrier.rotation * historicalRotation);
                CacheAuthoredHand();
            }
        }
    }
}
