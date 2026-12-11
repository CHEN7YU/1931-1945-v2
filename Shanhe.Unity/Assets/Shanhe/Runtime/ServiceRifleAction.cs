using System;
using System.Collections.Generic;
using Shanhe.Core;
using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed class ServiceRifleAction : MonoBehaviour
    {
        internal const float FirstPersonBoltLift = 0.24f;
        internal const float FirstPersonBoltTravel = 0.44f;
        internal const float FirstPersonCasingRelease = 0.70f;
        internal const float FirstPersonBoltLock = 0.95f;
        internal const float FirstPersonClipSeat = 0.48f;
        internal const float FirstPersonClipPress = 0.55f;
        internal const float FirstPersonClipWithdraw = 0.69f;
        private const float FirstPersonClipReveal = 0.32f;
        private const float FirstPersonClipFeedEnd = 0.68f;
        private const float FirstPersonClipHidden = 0.77f;
        private const float BoltHandReleasePhase = 0.87f;
        private const float BoltHandRegripSeconds = 0.155f;
        private const float BoltHandSettleSeconds = 0.265f;
        private Transform bolt;
        private Vector3 closedPosition;
        private Vector3 boltPalmOffset;
        private Transform loadingClip;
        private Vector3 clipSeat;
        private Transform[] cartridges;
        private Renderer muzzleFlash;
        private ParticleSystem muzzleSmoke;
        private bool firstPersonViewmodel;
        private float muzzleFlashRemaining;
        private bool ejectedThisCycle;
        private readonly List<EjectedCase> ejectedCases = new List<EjectedCase>();
        private struct EjectedCase
        {
            public Transform Transform;
            public Vector3 Velocity;
            public float Remaining;
        }

        public bool LoadingClipVisible => loadingClip != null && loadingClip.gameObject.activeSelf;
        public bool MuzzleFlashActive => muzzleFlash != null && muzzleFlash.enabled;
        public Transform LatestEjectedCase { get; private set; }
        public float HandWeight { get; private set; }
        internal float OpenHandWeight { get; private set; }
        public Vector3 OperatingPalm { get; private set; }
        public Quaternion OperatingRotation { get; private set; }
        public float ReloadProgress { get; private set; }
        public float BoltRetraction { get; private set; }
        public Vector3 LoadingThumbTarget { get; private set; }
        public float ThumbPressWeight { get; private set; }

        public void Initialize(Transform movingBolt, Vector3 knobCenter, Transform clip, Transform[] rounds, Renderer flash,
            bool firstPersonViewmodel, ParticleSystem smoke)
        {
            if (movingBolt == null) throw new ArgumentNullException(nameof(movingBolt));
            if (clip == null || rounds == null || rounds.Length != WeaponState.Capacity)
                throw new ArgumentException("The visible loading clip requires the rifle's five cartridge slots.");
            bolt = movingBolt;
            closedPosition = bolt.localPosition;
            boltPalmOffset = knobCenter + new Vector3(-0.005f, -0.027f, 0);
            OperatingRotation = bolt.rotation;
            loadingClip = clip;
            clipSeat = clip.localPosition;
            cartridges = rounds;
            muzzleFlash = flash;
            muzzleSmoke = smoke;
            this.firstPersonViewmodel = firstPersonViewmodel;
            if (muzzleFlash != null) muzzleFlash.enabled = false;
            loadingClip.gameObject.SetActive(false);
        }

        public void PlayMuzzleEffects()
        {
            if (muzzleFlash != null)
            {
                muzzleFlash.enabled = true;
                muzzleFlashRemaining = 0.055f;
            }
            if (muzzleSmoke != null) muzzleSmoke.Play();
        }

        public void Refresh(WeaponState state, float afterCycle = float.PositiveInfinity)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (bolt == null) throw new InvalidOperationException("The rifle needs a separate moving bolt.");
            float phase = state.IsCycling ? 1 - state.CycleRemaining / WeaponState.CycleDuration : 0;
            if (state.IsCycling && phase >= (firstPersonViewmodel ? FirstPersonCasingRelease : 0.52f) && !ejectedThisCycle)
            {
                EjectCase();
                ejectedThisCycle = true;
            }
            else if (!state.IsCycling)
            {
                ejectedThisCycle = false;
            }
            ReloadProgress = state.IsReloading ? 1 - state.ReloadRemaining / state.ReloadDuration : 0;
            float lift = firstPersonViewmodel
                ? Ramp(FirstPersonBoltLift, 0.44f, phase) * (1 - Ramp(0.82f, FirstPersonBoltLock, phase))
                : Ramp(0.06f, 0.25f, phase) * (1 - Ramp(0.79f, 0.96f, phase));
            float pull = firstPersonViewmodel
                ? Ramp(FirstPersonBoltTravel, 0.67f, phase) * (1 - Ramp(0.72f, 0.89f, phase))
                : Ramp(0.25f, 0.48f, phase) * (1 - Ramp(0.54f, 0.79f, phase));
            HandWeight = Ramp(0.01f, 0.17f, phase) * (1 - Ramp(0.91f, 1, phase));
            int missing = WeaponState.Capacity - state.Rounds;
            float feed = firstPersonViewmodel ? Ramp(FirstPersonClipPress, FirstPersonClipFeedEnd, ReloadProgress) :
                Ramp(0.48f, 0.72f, ReloadProgress);
            float feedTravel = feed * ((missing - 1) * 0.012f + 0.022f);
            float feedHeight = Mathf.Max(0.025f, clipSeat.y + (missing - 1) * 0.012f - feedTravel);
            LoadingThumbTarget = transform.TransformPoint(new Vector3(clipSeat.x, feedHeight + 0.006f, clipSeat.z - 0.024f));
            ThumbPressWeight = firstPersonViewmodel ?
                Ramp(0.49f, FirstPersonClipPress, ReloadProgress) * (1 - Ramp(0.66f, 0.72f, ReloadProgress)) :
                Ramp(0.43f, 0.49f, ReloadProgress) * (1 - Ramp(0.71f, 0.78f, ReloadProgress));
            if (state.IsReloading)
            {
                float t = ReloadProgress;
                lift = Ramp(0.01f, 0.12f, t) * (1 - Ramp(0.94f, 1, t));
                pull = Ramp(0.12f, 0.22f, t) * (1 - Ramp(0.84f, 0.94f, t));
                HandWeight = Ramp(0, 0.1f, t) * (1 - Ramp(0.94f, 1, t));
            }
            ApplyBoltPose(lift, pull);
            OpenHandWeight = 0;
            if (firstPersonViewmodel && !state.IsReloading)
            {
                // Regrip promptly while the remaining wrist motion eases past the cycle boundary.
                float releaseSeconds = state.IsCycling ? (phase - BoltHandReleasePhase) * WeaponState.CycleDuration :
                    afterCycle >= -0.0001f ? (1 - BoltHandReleasePhase) * WeaponState.CycleDuration + Mathf.Max(0, afterCycle) :
                    float.PositiveInfinity;
                float release = Mathf.Lerp(Ramp(0, BoltHandRegripSeconds, releaseSeconds),
                    Ramp(0, BoltHandSettleSeconds, releaseSeconds), 0.30f);
                HandWeight = (state.IsCycling ? Ramp(0.10f, 0.31f, phase) : 1) * (1 - release);
                if (HandWeight > 0)
                {
                    float approach = state.IsCycling
                        ? Ramp(0.13f, 0.24f, phase) * (1 - Ramp(0.28f, 0.43f, phase)) : 0;
                    OpenHandWeight = Mathf.Max(approach, 1.15f * release) * HandWeight;
                    OperatingPalm += transform.TransformVector(
                        new Vector3(0.009f, 0.066f, 0.024f) * approach +
                        new Vector3(0.031f, 0.005f, -0.026f) * release);
                    OperatingRotation *= Quaternion.Euler(10 * approach, -12 * approach, -40 * approach + 13 * release);
                }
            }
            float reveal = firstPersonViewmodel ? FirstPersonClipReveal : 0.34f;
            float seat = firstPersonViewmodel ? FirstPersonClipSeat : 0.44f;
            float withdraw = firstPersonViewmodel ? FirstPersonClipWithdraw : 0.73f;
            float withdrawn = firstPersonViewmodel ? 0.75f : 0.78f;
            loadingClip.localPosition = clipSeat;
            loadingClip.localRotation = Quaternion.identity;
            if (state.IsReloading)
            {
                float t = ReloadProgress;
                float present = firstPersonViewmodel ? Ramp(reveal, 0.395f, t) * (1 - Ramp(0.40f, seat, t)) : 0;
                float extracting = Ramp(withdraw, withdrawn, t);
                Vector3 withdrawal = new Vector3(0.1f, 0.1f, 0) * extracting;
                Vector3 pickup = transform.TransformPoint(firstPersonViewmodel
                    ? new Vector3(0.16f, -0.21f, -0.26f) : new Vector3(0.18f, -0.3f, -0.3f));
                Vector3 gripOffset = new Vector3(0.04f, 0.022f, 0);
                Vector3 feedPalm = transform.TransformPoint(new Vector3(clipSeat.x + gripOffset.x,
                    feedHeight + gripOffset.y, clipSeat.z) + withdrawal);
                float reach = Ramp(firstPersonViewmodel ? 0.225f : 0.21f, 0.32f, t) * (1 - Ramp(reveal, seat, t));
                float loading = Ramp(reveal, firstPersonViewmodel ? 0.41f : seat, t) *
                    (1 - Ramp(withdrawn, 0.84f, t));
                float sweep = firstPersonViewmodel ? Ramp(0.145f, 0.216f, t) * (1 - Ramp(reveal, 0.39f, t)) : 0;
                float sweepOver = sweep * (1 - reach) * (1 - loading);
                if (firstPersonViewmodel)
                {
                    feedPalm += transform.TransformVector(new Vector3(-0.027f, 0.012f, 0.020f) * ThumbPressWeight);
                    // Let the thumb follow the rounds without dragging the palm through the seated clip.
                    feedPalm += transform.TransformVector(new Vector3(0, 0.012f, 0.021f) * feed * (1 - extracting));
                    OperatingPalm = Vector3.Lerp(OperatingPalm,
                        transform.TransformPoint(new Vector3(0.026f, 0.101f, -0.048f)), sweep);
                }
                OperatingPalm = Vector3.Lerp(OperatingPalm, pickup, reach);
                OperatingPalm = Vector3.Lerp(OperatingPalm, feedPalm, loading) +
                    transform.TransformVector(new Vector3(0.035f, 0.069f, -0.015f) * present);
                OperatingRotation = Quaternion.Slerp(bolt.rotation, transform.rotation,
                    Mathf.Max(Mathf.Max(reach, loading), sweepOver));
                Quaternion showClip = Quaternion.Euler(0, -22 * present, -12 * present);
                OperatingRotation *= showClip;
                loadingClip.localRotation = showClip;
                loadingClip.localPosition = t < seat ?
                    transform.InverseTransformPoint(OperatingPalm) -
                        showClip * (gripOffset + Vector3.up * ((missing - 1) * 0.012f)) :
                    clipSeat + withdrawal;
                if (firstPersonViewmodel)
                {
                    float reachOver = Ramp(FirstPersonClipHidden, 0.82f, t) * (1 - Ramp(0.83f, 0.92f, t));
                    OperatingPalm += transform.TransformVector(new Vector3(-0.042f, 0.081f, 0.108f) * reachOver);
                    OperatingRotation *= Quaternion.Euler(-36 * sweepOver - 23 * reachOver,
                        -12 * sweepOver - 10 * reachOver, -15 * reachOver);
                    OpenHandWeight = 0.45f * sweepOver + 0.29f * ThumbPressWeight + 0.65f * reachOver;
                }
            }
            loadingClip.gameObject.SetActive(state.IsReloading && ReloadProgress >= reveal &&
                ReloadProgress < (firstPersonViewmodel ? FirstPersonClipHidden : 0.79f));
            for (int i = 0; i < cartridges.Length; i++)
            {
                float height = i * 0.012f - feedTravel;
                cartridges[i].gameObject.SetActive(i < missing && clipSeat.y + height >= 0.023f);
                cartridges[i].localPosition = new Vector3(0, height, 0);
            }
        }

        private void Update()
        {
            float seconds = Time.deltaTime;
            if (muzzleFlashRemaining > 0)
            {
                muzzleFlashRemaining = Mathf.Max(0, muzzleFlashRemaining - seconds);
                if (muzzleFlashRemaining == 0 && muzzleFlash != null) muzzleFlash.enabled = false;
            }
            for (int i = ejectedCases.Count - 1; i >= 0; i--)
            {
                EjectedCase casing = ejectedCases[i];
                if (casing.Transform == null || casing.Remaining <= 0)
                {
                    if (casing.Transform != null) Destroy(casing.Transform.gameObject);
                    ejectedCases.RemoveAt(i);
                    continue;
                }
                casing.Velocity += Physics.gravity * seconds;
                casing.Transform.position += casing.Velocity * seconds;
                casing.Transform.Rotate(new Vector3(420, 620, 360) * seconds, Space.Self);
                casing.Remaining -= seconds;
                ejectedCases[i] = casing;
            }
        }

        private void EjectCase()
        {
            if (cartridges == null || cartridges.Length == 0) return;
            GameObject casing = Instantiate(cartridges[0].gameObject);
            casing.name = "Ejected rifle casing";
            casing.transform.SetParent(null, true);
            casing.transform.SetPositionAndRotation(
                transform.TransformPoint(new Vector3(0.055f, 0.022f, -0.055f)),
                Quaternion.LookRotation(transform.right + transform.up * 0.3f, transform.forward));
            int layer = gameObject.layer;
            foreach (Transform part in casing.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = layer;
            foreach (Renderer renderer in casing.GetComponentsInChildren<Renderer>(true))
                if (renderer.name.Contains("bullet jacket")) renderer.enabled = false;
            casing.SetActive(true);
            ejectedCases.Add(new EjectedCase
            {
                Transform = casing.transform,
                Velocity = transform.TransformDirection(new Vector3(0.85f, 1.15f, 0.1f)),
                Remaining = 1.15f
            });
            LatestEjectedCase = casing.transform;
        }

        public void RefreshAuthoredCycle(WeaponState state, float unlock, float retraction)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (float.IsNaN(unlock) || float.IsInfinity(unlock) || unlock < 0 || unlock > 1)
                throw new ArgumentOutOfRangeException(nameof(unlock));
            if (float.IsNaN(retraction) || float.IsInfinity(retraction) || retraction < 0 || retraction > 1)
                throw new ArgumentOutOfRangeException(nameof(retraction));
            if (state.IsReloading)
                throw new InvalidOperationException("Authored bolt sampling does not provide a historical clip reload.");
            if (!state.IsCycling && (unlock > 0 || retraction > 0))
                throw new InvalidOperationException("A cancelled or completed cycle cannot retain an open authored bolt.");
            Refresh(state);
            ApplyBoltPose(unlock, retraction);
        }

        private void ApplyBoltPose(float lift, float pull)
        {
            BoltRetraction = pull * 0.1f;
            bolt.localPosition = closedPosition - Vector3.forward * BoltRetraction;
            bolt.localRotation = Quaternion.AngleAxis(75 * lift, Vector3.forward);
            OperatingPalm = bolt.TransformPoint(boltPalmOffset);
            OperatingRotation = bolt.rotation;
        }

        private static float Ramp(float start, float end, float value) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, value));
    }
}
