using System;
using System.Collections.Generic;
using Shanhe.Core;
using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed class PrototypeFeedback : MonoBehaviour
    {
        private const float ReloadLockProgress = 0.96f;
        private readonly Dictionary<Transform, AudioSource> sources = new Dictionary<Transform, AudioSource>();
        private readonly Dictionary<PrototypeDoor, AudioSource> doorSources = new Dictionary<PrototypeDoor, AudioSource>();
        private AudioSource localSource;
        private AudioClip shot;
        private AudioClip mechanism;
        private AudioClip viewShot, boltLift, boltSlide, boltBack, boltLock;
        private AudioClip reloadOpen, reloadLock, clipSeat, clipPress, clipOut;
        private AudioClip confirmation;
        private AudioClip alert;
        private AudioClip explosion;
        private AudioClip doorOpen;
        private AudioClip doorClose;
        private WeaponState observed;
        private bool wasCycling;
        private bool wasReloading;
        private float previousCycle, previousReload;
        private bool paused;
        private float hitUntil;
        private float damageUntil;

        public bool SoundEnabled { get; private set; } = true;
        public bool ShowingHit => Time.unscaledTime < hitUntil;
        public bool ShowingDamage => Time.unscaledTime < damageUntil;
        public float Recoil { get; private set; }
        public event Action<AudioClip, float> FirstPersonRifleCue;

        public void Initialize(bool firstPersonRifle)
        {
            localSource = gameObject.AddComponent<AudioSource>();
            localSource.playOnAwake = false;
            localSource.volume = 0.3f;
            shot = CreateSound("Shanhe synthetic rifle", 0.32f, 85, 0.8f, 20);
            mechanism = CreateSound("Shanhe synthetic mechanism", 0.09f, 1200, 0.55f, 42);
            if (firstPersonRifle)
            {
                viewShot = CreateRifleCue("Rifle report", 0.28f, 93, 18, 3, 0.82f, report: true);
                boltLift = CreateRifleCue("Bolt lift", 0.052f, 870, 90, 13, 0.48f);
                boltSlide = CreateBoltSlide();
                boltBack = CreateRifleCue("Bolt back", 0.12f, 1340, 46, 23, 0.64f);
                boltLock = CreateRifleCue("Bolt lock", 0.062f, 520, 92, 31, 0.73f);
                reloadOpen = CreateReloadCue("Bolt back", 0.14f, 73, 0.23f, 0.65f,
                    (0, 0.58f, 94), (0.046f, 0.74f, 158));
                clipSeat = CreateReloadCue("Clip seat", 0.052f, 43, 0.06f, 0.6f,
                    (0, 0.74f, 164), (0.014f, 0.32f, 142));
                clipPress = CreateReloadCue("Clip press", 0.22f, 59, 0.28f, 0.5f,
                    (0.008f, 0.42f, 115), (0.063f, 0.32f, 145), (0.137f, 0.45f, 151));
                clipOut = CreateReloadCue("Clip out", 0.1f, 67, 0.17f, 0.43f,
                    (0.006f, 0.47f, 143), (0.042f, 0.25f, 162));
                reloadLock = CreateReloadCue("Bolt lock", 0.1f, 79, 0.10f, 1.1f,
                    (0, 0.45f, 130), (0.026f, 0.97f, 165));
            }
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
            this.paused = paused;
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

        public void Shot(SoldierActor shooter, SoldierActor controlled) => Shot(shooter.transform, shooter == controlled);

        internal void Shot(Transform shooter, bool local)
        {
            if (local)
            {
                Recoil = 1;
                previousCycle = 0;
                if (viewShot != null)
                {
                    PlayRifleCue(viewShot, 0.95f);
                    return;
                }
            }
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
            source.spatialBlend = local ? 0 : 1;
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

        public void Observe(SoldierActor controlled, float seconds) => ObserveWeapon(controlled?.State.Weapon, seconds);

        internal void ObserveWeapon(WeaponState weapon, float seconds)
        {
            Recoil = Mathf.MoveTowards(Recoil, 0, seconds * 7);
            if (weapon == null) return;
            float cycle = weapon.IsCycling ? 1 - weapon.CycleRemaining / WeaponState.CycleDuration : 0;
            float reload = weapon.IsReloading ? 1 - weapon.ReloadRemaining / weapon.ReloadDuration : 0;
            if (weapon == observed)
            {
                if (viewShot != null && !paused)
                {
                    if (weapon.IsCycling)
                    {
                        PlayCrossed(boltLift, previousCycle, cycle, ServiceRifleAction.FirstPersonBoltLift);
                        PlayCrossed(boltSlide, previousCycle, cycle, ServiceRifleAction.FirstPersonBoltTravel);
                        PlayCrossed(boltBack, previousCycle, cycle, ServiceRifleAction.FirstPersonCasingRelease);
                        PlayCrossed(boltLock, previousCycle, cycle, ServiceRifleAction.FirstPersonBoltLock);
                    }
                    else if (wasCycling && previousCycle >= ServiceRifleAction.FirstPersonCasingRelease)
                        PlayCrossed(boltLock, previousCycle, 1, ServiceRifleAction.FirstPersonBoltLock);

                    if (weapon.IsReloading)
                    {
                        PlayCrossed(reloadOpen, previousReload, reload, 0.19f);
                        PlayCrossed(clipSeat, previousReload, reload, ServiceRifleAction.FirstPersonClipSeat);
                        PlayCrossed(clipPress, previousReload, reload, ServiceRifleAction.FirstPersonClipPress);
                        PlayCrossed(clipOut, previousReload, reload, ServiceRifleAction.FirstPersonClipWithdraw);
                        PlayCrossed(reloadLock, previousReload, reload, ReloadLockProgress);
                    }
                    else if (wasReloading && weapon.Rounds == WeaponState.Capacity &&
                        previousReload >= ServiceRifleAction.FirstPersonClipWithdraw)
                        PlayCrossed(reloadLock, previousReload, 1, ReloadLockProgress);
                }
                else if (viewShot == null && ((wasCycling && !weapon.IsCycling) ||
                    (!wasReloading && weapon.IsReloading) ||
                    (wasReloading && !weapon.IsReloading && weapon.Rounds == WeaponState.Capacity)))
                    PlayLocal(mechanism);
            }
            else
            {
                observed = weapon;
                Recoil = 0;
            }
            wasCycling = weapon.IsCycling;
            wasReloading = weapon.IsReloading;
            previousCycle = cycle;
            previousReload = reload;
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
            previousCycle = previousReload = 0;
            Recoil = 0;
            hitUntil = damageUntil = 0;
        }

        private void PlayLocal(AudioClip clip)
        {
            if (!Application.isBatchMode) localSource.PlayOneShot(clip);
        }

        private void PlayCrossed(AudioClip clip, float previous, float current, float cue)
        {
            if (previous < cue && current >= cue) PlayRifleCue(clip, 0.55f);
        }

        private void PlayRifleCue(AudioClip clip, float gain)
        {
            if (paused || !SoundEnabled) return;
            FirstPersonRifleCue?.Invoke(clip, gain * localSource.volume);
            if (!Application.isBatchMode) localSource.PlayOneShot(clip, gain);
        }

        private static AudioClip CreateRifleCue(string name, float duration, float root, float decay,
            int seed, float strength, bool report = false)
        {
            const int sampleRate = 22050;
            var samples = new float[(int)(sampleRate * duration)];
            var random = new System.Random(seed);
            float low = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)sampleRate;
                float white = (float)random.NextDouble() * 2 - 1;
                low += (white - low) * 0.19f;
                float tone = 2 * Mathf.PI * root * t;
                float ring = 0.32f * Mathf.Sin(tone) + 0.19f * Mathf.Sin(tone * 1.59f);
                float transient = (white - low) * (0.62f * Mathf.Exp(-120 * t));
                float envelope = Mathf.Min(1, t * 3800) * Mathf.Min(1, (duration - t) * 200);
                if (report)
                {
                    transient += 0.85f * low * Mathf.Exp(-31 * t) + 0.18f * white * Mathf.Exp(-24 * t);
                    ring *= 0.75f;
                }
                samples[i] = strength * envelope * (transient + (ring + 0.62f * low) * Mathf.Exp(-decay * t));
            }
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
            if (!clip.SetData(samples, 0)) throw new InvalidOperationException($"Could not generate audio samples for {name}.");
            return clip;
        }

        private static AudioClip CreateBoltSlide()
        {
            const int sampleRate = 22050;
            const string name = "Bolt slide";
            var samples = new float[(int)(sampleRate * 0.29f)];
            var random = new System.Random(19);
            float previous = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)random.NextDouble() * 2 - 1;
                float grain = noise - previous;
                previous = noise;
                float stroke = Mathf.Sin(Mathf.PI * i / samples.Length);
                float chatter = 0.64f + 0.24f * Mathf.Sin(260 * t) + 0.12f * Mathf.Sin(617 * t);
                samples[i] = 0.13f * grain * stroke * chatter;
            }
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
            if (!clip.SetData(samples, 0)) throw new InvalidOperationException($"Could not generate audio samples for {name}.");
            return clip;
        }

        private static AudioClip CreateReloadCue(string name, float duration, int seed, float friction, float body,
            params (float start, float strength, float decay)[] contacts)
        {
            const int sampleRate = 22050;
            var samples = new float[(int)(sampleRate * duration)];
            var random = new System.Random(seed);
            float low = 0, surface = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)random.NextDouble() * 2 - 1;
                low += (noise - low) * 0.13f;
                surface += (noise - surface) * 0.66f;
                float edge = surface - low;
                float grit = noise - surface;
                float impact = 0;
                foreach (var contact in contacts)
                {
                    float age = t - contact.start;
                    if (age >= 0)
                        impact += contact.strength * (1 - Mathf.Exp(-2100 * age)) * Mathf.Exp(-contact.decay * age);
                }
                float scrape = friction * Mathf.Sin(Mathf.PI * t / duration);
                float tail = Mathf.Min(1, (duration - t) * 200);
                samples[i] = tail * (impact * (edge + body * low + 0.42f * grit) +
                    scrape * (0.74f * edge + 0.64f * grit));
            }
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
            if (!clip.SetData(samples, 0)) throw new InvalidOperationException($"Could not generate audio samples for {name}.");
            return clip;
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
            if (viewShot != null)
            {
                Destroy(viewShot);
                Destroy(boltLift);
                Destroy(boltSlide);
                Destroy(boltBack);
                Destroy(boltLock);
                Destroy(reloadOpen);
                Destroy(reloadLock);
                Destroy(clipSeat);
                Destroy(clipPress);
                Destroy(clipOut);
            }
            if (confirmation != null) Destroy(confirmation);
            if (alert != null) Destroy(alert);
            if (explosion != null) Destroy(explosion);
            if (doorOpen != null) Destroy(doorOpen);
            if (doorClose != null) Destroy(doorClose);
        }
    }
}
