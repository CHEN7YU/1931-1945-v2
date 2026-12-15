using UnityEngine;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    internal sealed class NanjingAmbience : MonoBehaviour
    {
        private AudioClip windLoop, waterLoop, footstep;
        private AudioSource water, steps;
        private CharacterController walker;
        private Vector3 previousFoot;
        private float walked;
        private int step;

        internal void Initialize(CharacterController character)
        {
            walker = character;
            previousFoot = character.transform.position;
            windLoop = MakeSound("Winter wind through the city", 9, 0);
            waterLoop = MakeSound("Low current and lapping waves", 7, 1);
            footstep = MakeSound("Leather sole on stone", 0.19f, 2);
            Loop(windLoop, 0.10f);
            water = Loop(waterLoop, 0.05f);
            steps = gameObject.AddComponent<AudioSource>();
            steps.playOnAwake = false;
        }

        private AudioSource Loop(AudioClip clip, float gain)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = true;
            source.volume = gain;
            source.Play();
            return source;
        }

        private void Update()
        {
            if (walker == null) return;
            Vector3 p = walker.transform.position;
            float distance = Mathf.Min(Mathf.Abs(p.z - BridgeZ), Mathf.Abs(p.x + ShoreX));
            water.volume = 0.025f + 0.17f * (1 - Mathf.SmoothStep(0, 1, distance / 30));
            Vector3 delta = p - previousFoot;
            previousFoot = p;
            if (!walker.enabled || !walker.isGrounded || delta.sqrMagnitude > 3.5f) { walked = 0; return; }
            walked += new Vector2(delta.x, delta.z).magnitude;
            if (walked < 1.08f) return;
            walked -= 1.08f;
            steps.pitch = 0.88f + (step++ % 5) * 0.047f;
            steps.PlayOneShot(footstep, 0.25f);
        }

        private static AudioClip MakeSound(string title, float seconds, int mode)
        {
            const int sampling = 22050;
            var rng = new System.Random(814 + mode);
            var samples = new float[Mathf.RoundToInt(sampling * seconds)];
            float low = 0, middle = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)sampling;
                float white = (float)(rng.NextDouble() * 2 - 1);
                low += (white - low) * (mode == 0 ? 0.016f : 0.037f);
                middle += (white - middle) * 0.24f;
                float pulse = 0.57f + 0.28f * Mathf.Sin(t * (mode == 0 ? 1.66f : 3.82f)) + 0.15f * Mathf.Cos(t * 0.98f);
                float fade = Mathf.Clamp01(Mathf.Min(t, seconds - t) * 9f);
                if (mode == 2)
                    samples[i] = (middle * 0.47f + low * 1.31f + Mathf.Sin(t * 610) * 0.10f) *
                        Mathf.Exp(-t * 29) * Mathf.Clamp01(t * 580);
                else samples[i] = (low * 0.99f + middle * (mode == 1 ? 0.21f : 0.09f)) * pulse * fade;
            }
            var clip = AudioClip.Create(title, samples.Length, 1, sampling, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (windLoop != null) Destroy(windLoop);
            if (waterLoop != null) Destroy(waterLoop);
            if (footstep != null) Destroy(footstep);
        }
    }
}
