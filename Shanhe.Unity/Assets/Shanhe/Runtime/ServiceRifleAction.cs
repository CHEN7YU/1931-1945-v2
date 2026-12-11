using System;
using System.Collections.Generic;
using Shanhe.Core;
using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed class ServiceRifleAction : MonoBehaviour
    {
        private Transform bolt;
        private Vector3 closedPosition;
        private Transform loadingClip;
        private Vector3 clipSeat;
        private Transform[] cartridges;
        private Renderer muzzleFlash;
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
        public Vector3 OperatingPalm { get; private set; }
        public Quaternion OperatingRotation { get; private set; }
        public float ReloadProgress { get; private set; }
        public float BoltRetraction { get; private set; }
        public Vector3 LoadingThumbTarget { get; private set; }
        public float ThumbPressWeight { get; private set; }

        public void Initialize(Transform movingBolt, Transform clip, Transform[] rounds, Renderer flash)
        {
            if (movingBolt == null) throw new ArgumentNullException(nameof(movingBolt));
            if (clip == null || rounds == null || rounds.Length != WeaponState.Capacity)
                throw new ArgumentException("The visible loading clip requires the rifle's five cartridge slots.");
            bolt = movingBolt;
            closedPosition = bolt.localPosition;
            OperatingRotation = bolt.rotation;
            loadingClip = clip;
            clipSeat = clip.localPosition;
            cartridges = rounds;
            muzzleFlash = flash;
            if (muzzleFlash != null) muzzleFlash.enabled = false;
            loadingClip.gameObject.SetActive(false);
        }

        public void PlayMuzzleFlash()
        {
            if (muzzleFlash == null) return;
            muzzleFlash.enabled = true;
            muzzleFlashRemaining = 0.055f;
        }

        public void Refresh(WeaponState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (bolt == null) throw new InvalidOperationException("The rifle needs a separate moving bolt.");
            float phase = state.IsCycling ? 1 - state.CycleRemaining / WeaponState.CycleDuration : 0;
            if (state.IsCycling && phase >= 0.52f && !ejectedThisCycle)
            {
                EjectCase();
                ejectedThisCycle = true;
            }
            else if (!state.IsCycling)
            {
                ejectedThisCycle = false;
            }
            ReloadProgress = state.IsReloading ? 1 - state.ReloadRemaining / state.ReloadDuration : 0;
            float lift = Ramp(0.06f, 0.25f, phase) * (1 - Ramp(0.79f, 0.96f, phase));
            float pull = Ramp(0.25f, 0.48f, phase) * (1 - Ramp(0.54f, 0.79f, phase));
            HandWeight = state.IsCycling ? Ramp(0.01f, 0.17f, phase) * (1 - Ramp(0.91f, 1, phase)) : 0;
            int missing = WeaponState.Capacity - state.Rounds;
            float feedTravel = Ramp(0.48f, 0.72f, ReloadProgress) * ((missing - 1) * 0.012f + 0.022f);
            float feedHeight = Mathf.Max(0.025f, clipSeat.y + (missing - 1) * 0.012f - feedTravel);
            LoadingThumbTarget = transform.TransformPoint(new Vector3(clipSeat.x, feedHeight + 0.006f, clipSeat.z - 0.024f));
            ThumbPressWeight = state.IsReloading ?
                Ramp(0.43f, 0.49f, ReloadProgress) * (1 - Ramp(0.71f, 0.78f, ReloadProgress)) : 0;
            if (state.IsReloading)
            {
                float t = ReloadProgress;
                lift = Ramp(0.01f, 0.12f, t) * (1 - Ramp(0.94f, 1, t));
                pull = Ramp(0.12f, 0.22f, t) * (1 - Ramp(0.84f, 0.94f, t));
                HandWeight = Ramp(0, 0.1f, t) * (1 - Ramp(0.94f, 1, t));
            }
            ApplyBoltPose(lift, pull);
            loadingClip.localPosition = clipSeat;
            if (state.IsReloading)
            {
                float t = ReloadProgress;
                Vector3 withdrawal = new Vector3(0.1f, 0.1f, 0) * Ramp(0.73f, 0.78f, t);
                Vector3 pickup = transform.TransformPoint(new Vector3(0.18f, -0.3f, -0.3f));
                Vector3 gripOffset = new Vector3(0.04f, 0.022f, 0);
                Vector3 feed = transform.TransformPoint(new Vector3(clipSeat.x + gripOffset.x,
                    feedHeight + gripOffset.y, clipSeat.z) + withdrawal);
                float reach = Ramp(0.21f, 0.32f, t) * (1 - Ramp(0.34f, 0.44f, t));
                float loading = Ramp(0.34f, 0.44f, t) * (1 - Ramp(0.78f, 0.84f, t));
                OperatingPalm = Vector3.Lerp(OperatingPalm, pickup, reach);
                OperatingPalm = Vector3.Lerp(OperatingPalm, feed, loading);
                OperatingRotation = Quaternion.Slerp(bolt.rotation, transform.rotation, Mathf.Max(reach, loading));
                loadingClip.localPosition = t < 0.44f ?
                    transform.InverseTransformPoint(OperatingPalm) - gripOffset -
                        Vector3.up * ((missing - 1) * 0.012f) :
                    clipSeat + withdrawal;
            }
            loadingClip.gameObject.SetActive(state.IsReloading && ReloadProgress >= 0.34f && ReloadProgress < 0.79f);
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
            OperatingPalm = bolt.TransformPoint(new Vector3(0.043f, -0.025f, 0));
            OperatingRotation = bolt.rotation;
        }

        private static float Ramp(float start, float end, float value) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, value));
    }
}
