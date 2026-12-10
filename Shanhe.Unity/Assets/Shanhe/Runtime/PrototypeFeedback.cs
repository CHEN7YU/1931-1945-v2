using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed class PrototypeFeedback : MonoBehaviour
    {
        private readonly Dictionary<SoldierActor, AudioSource> sources = new Dictionary<SoldierActor, AudioSource>();
        private readonly Dictionary<PrototypeDoor, AudioSource> doorSources = new Dictionary<PrototypeDoor, AudioSource>();
        private AudioSource localSource;
        private AudioClip shot;
        private AudioClip mechanism;
        private AudioClip confirmation;
        private AudioClip alert;
        private AudioClip explosion;
        private AudioClip doorOpen;
        private AudioClip doorClose;
        private SoldierActor observed;
        private bool wasCycling;
        private bool wasReloading;
        private float hitUntil;
        private float damageUntil;

        public bool SoundEnabled { get; private set; } = true;
        public bool ShowingHit => Time.unscaledTime < hitUntil;
        public bool ShowingDamage => Time.unscaledTime < damageUntil;
        public float Recoil { get; private set; }

        public void Initialize()
        {
            localSource = gameObject.AddComponent<AudioSource>();
            localSource.playOnAwake = false;
            localSource.volume = 0.3f;
            shot = CreateSound("Shanhe synthetic rifle", 0.32f, 85, 0.8f, 20);
            mechanism = CreateSound("Shanhe synthetic mechanism", 0.09f, 1200, 0.55f, 42);
            confirmation = CreateSound("Shanhe hit confirmation", 0.075f, 1600, 0.05f, 50);
            alert = CreateSound("Shanhe wave signal", 0.3f, 660, 0, 7);
            explosion = CreateSound("Shanhe synthetic grenade", 0.6f, 55, 0.88f, 7);
            doorOpen = CreateSound("Shanhe door hinge opening", 0.24f, 210, 0.35f, 12);
            doorClose = CreateSound("Shanhe door hinge closing", 0.19f, 140, 0.45f, 17);
        }

        public void BindDoor(PrototypeDoor door)
        {
            if (doorSources.ContainsKey(door)) return;
            var source = door.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = 0.22f;
            source.spatialBlend = 1;
            source.minDistance = 1;
            source.maxDistance = 14;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.mute = !SoundEnabled;
            doorSources.Add(door, source);
            door.MotionStarted += DoorMotionStarted;
        }

        private void DoorMotionStarted(PrototypeDoor door, bool opening)
        {
            AudioSource source = doorSources[door];
            source.clip = opening ? doorOpen : doorClose;
            if (!Application.isBatchMode) source.Play();
        }

        public void ToggleSound()
        {
            SoundEnabled = !SoundEnabled;
            localSource.mute = !SoundEnabled;
            foreach (AudioSource source in sources.Values)
                if (source != null) source.mute = !SoundEnabled;
            foreach (AudioSource source in doorSources.Values)
                if (source != null) source.mute = !SoundEnabled;
        }

        public void SetPaused(bool paused)
        {
            if (localSource == null) return;
            if (paused) localSource.Pause();
            else localSource.UnPause();
            foreach (AudioSource source in sources.Values)
            {
                if (source == null) continue;
                if (paused) source.Pause();
                else source.UnPause();
            }
            foreach (AudioSource source in doorSources.Values)
            {
                if (source == null) continue;
                if (paused) source.Pause();
                else source.UnPause();
            }
        }

        public void Shot(SoldierActor shooter, SoldierActor controlled)
        {
            if (shooter == controlled) Recoil = 1;
            if (Application.isBatchMode) return;
            if (!sources.TryGetValue(shooter, out AudioSource source))
            {
                source = shooter.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.volume = 0.3f;
                source.minDistance = 3;
                source.maxDistance = 65;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.mute = !SoundEnabled;
                sources.Add(shooter, source);
            }
            source.spatialBlend = shooter == controlled ? 0 : 1;
            source.PlayOneShot(shot);
        }

        public void Hit()
        {
            hitUntil = Time.unscaledTime + 0.18f;
            PlayLocal(confirmation);
        }

        public void Damage() => damageUntil = Time.unscaledTime + 0.35f;
        public void WaveSignal() => PlayLocal(alert);
        public void Explosion() => PlayLocal(explosion);

        public void Observe(SoldierActor controlled, float seconds)
        {
            Recoil = Mathf.MoveTowards(Recoil, 0, seconds * 7);
            if (controlled == null) return;
            var weapon = controlled.State.Weapon;
            if (controlled == observed)
            {
                if ((wasCycling && !weapon.IsCycling) ||
                    (!wasReloading && weapon.IsReloading) ||
                    (wasReloading && !weapon.IsReloading && weapon.Rounds == 5))
                    PlayLocal(mechanism);
            }
            else
            {
                observed = controlled;
                Recoil = 0;
            }
            wasCycling = weapon.IsCycling;
            wasReloading = weapon.IsReloading;
        }

        public void ResetEncounter()
        {
            sources.Clear();
            localSource.Stop();
            foreach (AudioSource source in doorSources.Values)
                if (source != null) source.Stop();
            ResetControl();
        }

        public void ResetControl()
        {
            observed = null;
            wasCycling = wasReloading = false;
            Recoil = 0;
            hitUntil = damageUntil = 0;
        }

        private void PlayLocal(AudioClip clip)
        {
            if (!Application.isBatchMode) localSource.PlayOneShot(clip);
        }

        private static AudioClip CreateSound(string clipName, float duration, float frequency, float noise, float decay)
        {
            const int sampleRate = 22050;
            var samples = new float[(int)(sampleRate * duration)];
            var random = new System.Random(1937);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / sampleRate;
                float tone = Mathf.Sin(2 * Mathf.PI * frequency * t);
                float transient = (float)(random.NextDouble() * 2 - 1);
                float attack = Mathf.Min(1, t * 2000);
                samples[i] = (tone * (1 - noise) + transient * noise) * Mathf.Exp(-t * decay) * attack * 0.8f;
            }
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, sampleRate, false);
            if (!clip.SetData(samples, 0))
                throw new InvalidOperationException($"Could not generate audio samples for {clipName}.");
            return clip;
        }

        private void OnDestroy()
        {
            foreach (var pair in doorSources)
            {
                if (pair.Key != null) pair.Key.MotionStarted -= DoorMotionStarted;
                if (pair.Value != null) Destroy(pair.Value);
            }
            if (shot != null) Destroy(shot);
            if (mechanism != null) Destroy(mechanism);
            if (confirmation != null) Destroy(confirmation);
            if (alert != null) Destroy(alert);
            if (explosion != null) Destroy(explosion);
            if (doorOpen != null) Destroy(doorOpen);
            if (doorClose != null) Destroy(doorClose);
        }
    }
}
