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
        private const float FirstPersonClipEntry = 0.29f;
        private const float FirstPersonClipReveal = 0.32f;
        private const float FirstPersonClipFeedEnd = 0.68f;
        private const float FirstPersonClipLetGo = 0.75f;
        private const float FirstPersonClipOffscreen = 0.815f;
        private const float BoltHandReleasePhase = 0.87f;
        private const float BoltHandRegripSeconds = 0.155f;
        private const float BoltHandSettleSeconds = 0.265f;
        private Transform bolt;
        private Vector3 closedPosition;
        private Vector3 boltPalmOffset;
        private Transform loadingClip;
        private Vector3 clipSeat;
        private Transform[] cartridges;
        private Bounds cartridgeBounds;
        private Renderer muzzleFlash;
        private ParticleSystem muzzleSmoke;
        private bool firstPersonViewmodel;
        private float muzzleFlashRemaining;
        private LineRenderer muzzleTrace;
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
        internal float ClipGripWeight { get; private set; }
        internal float ClipSupportWeight { get; private set; }
        internal float ClipSideWeight { get; private set; }
        internal Vector3 ClipSide => loadingClip.right;
        internal Vector3 ClipUp => loadingClip.up;
        internal Vector3? VisibleStackEdge { get; private set; }
        internal bool HasFirstPersonLoadingPose => firstPersonViewmodel;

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
            if (firstPersonViewmodel)
            {
                bool firstVertex = true;
                foreach (MeshFilter part in rounds[0].GetComponentsInChildren<MeshFilter>())
                    foreach (Vector3 vertex in part.sharedMesh.vertices)
                    {
                        Vector3 local = rounds[0].InverseTransformPoint(part.transform.TransformPoint(vertex));
                        if (firstVertex)
                        {
                            cartridgeBounds = new Bounds(local, Vector3.zero);
                            firstVertex = false;
                        }
                        else cartridgeBounds.Encapsulate(local);
                    }
                if (firstVertex) throw new InvalidOperationException("The viewmodel cartridges need visible mesh geometry.");
            }
            if (muzzleFlash != null) muzzleFlash.enabled = false;
            loadingClip.gameObject.SetActive(false);
        }

        public void PlayMuzzleEffects(LineRenderer trace = null)
        {
            muzzleTrace = trace;
            if (muzzleFlash != null)
            {
                muzzleFlash.enabled = true;
                muzzleFlashRemaining = 0.055f;
            }
            if (muzzleSmoke != null) muzzleSmoke.Play();
        }

        internal void SetShotEffectsVisible(bool visible)
        {
            if (muzzleFlash != null) muzzleFlash.forceRenderingOff = !visible;
            if (muzzleTrace != null) muzzleTrace.enabled = visible;
        }

        internal void RefreshMuzzleTrace()
        {
            if (muzzleTrace != null)
                muzzleTrace.SetPosition(0, transform.TransformPoint(PrototypeArt.ServiceRifleMuzzle));
        }

        public void Refresh(WeaponState state, float afterCycle = float.PositiveInfinity)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (bolt == null) throw new InvalidOperationException("The rifle needs a separate moving bolt.");
            RefreshMuzzleTrace();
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
            float thumbDepth = firstPersonViewmodel ? 0.006f : 0.024f;
            float thumbHeight = firstPersonViewmodel ? 0.015f : 0.006f;
            LoadingThumbTarget = transform.TransformPoint(new Vector3(clipSeat.x, feedHeight + thumbHeight, clipSeat.z - thumbDepth));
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
            ClipGripWeight = 0;
            ClipSupportWeight = 0;
            ClipSideWeight = 0;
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
            float withdrawn = firstPersonViewmodel ? FirstPersonClipLetGo : 0.78f;
            loadingClip.localPosition = clipSeat;
            loadingClip.localRotation = Quaternion.identity;
            if (state.IsReloading)
            {
                float t = ReloadProgress;
                float present = firstPersonViewmodel ? Ramp(reveal, 0.395f, t) * (1 - Ramp(0.40f, seat, t)) : 0;
                float gather = firstPersonViewmodel ? Ramp(0.235f, 0.308f, t) * (1 - Ramp(0.322f, 0.39f, t)) : 0;
                float extracting = Ramp(withdraw, withdrawn, t);
                float dip = firstPersonViewmodel ? Ramp(0.703f, withdrawn, t) : 0;
                Vector3 withdrawal = firstPersonViewmodel
                    ? new Vector3(0.115f * extracting, 0.006f * extracting - 0.068f * dip, -0.012f * dip)
                    : new Vector3(0.1f, 0.1f, 0) * extracting;
                Vector3 pickup = transform.TransformPoint(firstPersonViewmodel
                    ? new Vector3(0.156f, 0.008f, -0.169f) : new Vector3(0.18f, -0.3f, -0.3f));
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
                    feedPalm += transform.TransformVector(new Vector3(-0.024f, 0.019f, 0.045f) * ThumbPressWeight);
                    // Let the thumb follow the rounds without dragging the palm through the seated clip.
                    feedPalm += transform.TransformVector(new Vector3(0, 0.012f, 0.021f) * feed * (1 - extracting));
                    float followThrough = Ramp(0.66f, withdraw, t) * (1 - Ramp(withdrawn, 0.82f, t));
                    feedPalm += transform.TransformVector(new Vector3(0, -0.009f, 0.008f) * followThrough);
                    OperatingPalm = Vector3.Lerp(OperatingPalm,
                        transform.TransformPoint(new Vector3(0.026f, 0.101f, -0.048f)), sweep);
                }
                OperatingPalm = Vector3.Lerp(OperatingPalm, pickup, reach);
                OperatingPalm = Vector3.Lerp(OperatingPalm, feedPalm, loading) +
                    transform.TransformVector(new Vector3(0.035f, 0.069f, -0.015f) * present);
                OperatingRotation = Quaternion.Slerp(bolt.rotation, transform.rotation,
                    Mathf.Max(Mathf.Max(reach, loading), sweepOver));
                Quaternion showClip = Quaternion.Euler(12 * gather, 32 * gather - 22 * present, 32 * gather - 12 * present);
                OperatingRotation *= showClip;
                loadingClip.localRotation = showClip;
                loadingClip.localPosition = t < seat ?
                    transform.InverseTransformPoint(OperatingPalm) -
                        showClip * (gripOffset + Vector3.up * ((missing - 1) * 0.012f)) :
                    clipSeat + withdrawal;
                if (firstPersonViewmodel)
                {
                    ClipSupportWeight = Ramp(0.30f, 0.352f, t) * (1 - Ramp(0.66f, FirstPersonClipWithdraw, t));
                    ClipSideWeight = ClipSupportWeight * (1 - Ramp(0.52f, 0.566f, t));
                    if (t < seat)
                    {
                        // Bring the clip into the turned hand from below the overlay, without taking the wrist out of frame.
                        float tucked = 1 - Ramp(0.297f, 0.352f, t);
                        loadingClip.localPosition += new Vector3(0.003f, -0.145f, -0.004f) * tucked;
                    }
                    ClipGripWeight = Ramp(0.315f, 0.359f, t) * (1 - Ramp(seat, FirstPersonClipPress, t));
                    if (ClipGripWeight > 0)
                    {
                        Vector3 clipThumb = loadingClip.TransformPoint(new Vector3(0.012f,
                            (missing - 1) * 0.012f + 0.015f, -0.021f));
                        LoadingThumbTarget = Vector3.Lerp(clipThumb, LoadingThumbTarget, Ramp(seat, 0.535f, t));
                    }
                    // Offset the hand alone; shifting the clip by the same amount would retain the overlap.
                    OperatingPalm += loadingClip.right * (0.014f * ClipSideWeight);
                    float drop = Ramp(FirstPersonClipLetGo, FirstPersonClipOffscreen, t);
                    // Start clearing sideways before turning the empty clip past the fingers.
                    float turn = Ramp(0.70f, 0.735f, t);
                    float tuck = Ramp(0.695f, withdrawn, t);
                    loadingClip.localRotation *= Quaternion.Euler(57 * turn, 46 * turn, -12 * turn);
                    loadingClip.localPosition += new Vector3(-0.024f, -0.18f, 0.025f) * tuck;
                    float handDip = dip * (1 - drop);
                    OperatingRotation *= Quaternion.Euler(8 * handDip, -14 * handDip, -28 * handDip);
                    // Clear the overlay before hiding the prop, rather than removing it in the palm.
                    loadingClip.localPosition += new Vector3(0.50f, -0.64f, -0.12f) * drop;
                    loadingClip.localRotation *= Quaternion.Euler(36 * drop, -28 * drop, -55 * drop);
                    float reachOver = Ramp(0.77f, 0.82f, t) * (1 - Ramp(0.83f, 0.92f, t));
                    float clearKnob = Ramp(0.843f, 0.873f, t) * (1 - Ramp(0.905f, 0.965f, t));
                    OperatingPalm += transform.TransformVector(new Vector3(-0.042f, 0.081f, 0.108f) * reachOver +
                        new Vector3(0.042f, 0.013f, -0.004f) * clearKnob);
                    OperatingRotation *= Quaternion.Euler(-36 * sweepOver - 23 * reachOver,
                        -12 * sweepOver - 10 * reachOver, -15 * reachOver);
                    float release = Ramp(0.738f, 0.766f, t) * (1 - Ramp(0.77f, 0.81f, t));
                    OpenHandWeight = 0.45f * sweepOver + 0.29f * ThumbPressWeight + 0.65f * reachOver + 0.34f * release;
                }
            }
            float clipEntry = firstPersonViewmodel ? FirstPersonClipEntry : reveal;
            loadingClip.gameObject.SetActive(state.IsReloading && ReloadProgress >= clipEntry &&
                ReloadProgress < (firstPersonViewmodel ? FirstPersonClipOffscreen : 0.79f));
            VisibleStackEdge = null;
            Vector3 cartridgePivot = new Vector3(cartridgeBounds.center.x, cartridgeBounds.center.y,
                cartridgeBounds.min.z);
            for (int i = 0; i < cartridges.Length; i++)
            {
                float height = i * 0.012f - feedTravel;
                cartridges[i].gameObject.SetActive(i < missing && clipSeat.y + height >= 0.023f);
                float tilt = 0;
                if (firstPersonViewmodel && state.IsReloading && i < missing)
                {
                    int rank = missing - i - 1;
                    float peak = 0.59f + rank * 0.018f;
                    float pulse = Mathf.Clamp01((ReloadProgress - (peak - 0.055f)) / 0.11f);
                    tilt = (6.3f - rank * 0.75f) * Mathf.Sin(Mathf.PI * pulse);
                }
                Quaternion rotation = Quaternion.AngleAxis(tilt, Vector3.right);
                cartridges[i].localRotation = rotation;
                cartridges[i].localPosition = new Vector3(0, height, 0) + cartridgePivot -
                    rotation * cartridgePivot;
                if (firstPersonViewmodel && LoadingClipVisible && cartridges[i].gameObject.activeSelf)
                {
                    Vector3 center = cartridges[i].localPosition + rotation * cartridgeBounds.center;
                    Vector3 extent = rotation * cartridgeBounds.extents;
                    extent = new Vector3(Mathf.Abs(extent.x), Mathf.Abs(extent.y), Mathf.Abs(extent.z));
                    VisibleStackEdge = loadingClip.TransformPoint(center.x + extent.x, center.y + extent.y, 0);
                }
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
