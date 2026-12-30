using System;
using System.Collections.Generic;

namespace VirtualMuseum.App
{
    /// <summary>What a struck object is made of: its partials (frequency ratio, gain, decay per second).</summary>
    public enum Timbre { Wood, Marimba, Metal, Plastic, Bell }

    /// <summary>
    /// Small additive / noise synthesizer for the feedback sounds (no audio asset): struck objects, pitch glides,
    /// filtered noise, layered on a mono buffer. Pure computation, deterministic: the same calls give the same samples.
    /// The Quest's speakers play almost nothing under 200 Hz: the low sounds always carry something above.
    /// </summary>
    public sealed class SoundSynth
    {
        public const int Rate = 44100;
        const int AttackSamples = 60;       // 1.4 ms: sharp, without the pop of a square start
        const float FadeOut = 0.005f, MaxPartial = 15000f, MaxNoiseCentre = 7000f;

        static readonly Dictionary<Timbre, (float ratio, float gain, float decay)[]> Partials = new()
        {
            [Timbre.Wood] = new[] { (1f, 1f, 38f), (2.76f, 0.45f, 75f), (5.4f, 0.2f, 140f) },
            [Timbre.Marimba] = new[] { (1f, 1f, 9f), (3.93f, 0.25f, 30f), (9.2f, 0.08f, 70f) },
            [Timbre.Metal] = new[] { (1f, 1f, 16f), (2.32f, 0.7f, 22f), (3.85f, 0.5f, 30f), (5.9f, 0.35f, 45f) },
            [Timbre.Plastic] = new[] { (1f, 1f, 28f), (1.83f, 0.6f, 38f), (3.1f, 0.3f, 60f) },
            [Timbre.Bell] = new[] { (1f, 1f, 3.2f), (2f, 0.5f, 4.5f), (3f, 0.28f, 6.5f), (4.2f, 0.14f, 10f) },
        };

        readonly float[] data;
        readonly Random random = new(7);

        public SoundSynth(float seconds) => data = new float[Math.Max(1, (int)(seconds * Rate))];

        /// <summary>Hit an object at <paramref name="at"/> seconds.</summary>
        public SoundSynth Strike(float at, float frequency, Timbre timbre, float gain = 1f)
        {
            int start = (int)(at * Rate);
            foreach (var (ratio, partialGain, decay) in Partials[timbre])
            {
                float f = frequency * ratio;
                if (f > MaxPartial) continue;
                // Rotating phasor instead of one Sin per sample: the whole palette is rendered when the app starts.
                double w = 2 * Math.PI * f / Rate, cos = Math.Cos(w), sin = Math.Sin(w), damping = Math.Exp(-decay / Rate);
                double x = 1, y = 0, level = gain * partialGain;
                for (int i = 0; start + i < data.Length; i++)
                {
                    data[start + i] += (float)(y * level) * Math.Min(1f, i / (float)AttackSamples);
                    (x, y) = (x * cos - y * sin, x * sin + y * cos);
                    level *= damping;
                }
            }
            return this;
        }

        /// <summary>Dying sine whose pitch slides: thud (falling), pop (rising).</summary>
        public SoundSynth Glide(float at, float from, float to, float length, float gain = 1f)
        {
            int start = (int)(at * Rate), n = (int)(length * Rate);
            double phase = 0;
            for (int i = 0; i < n && start + i < data.Length; i++)
            {
                float t = i / (float)n;
                phase += 2 * Math.PI * (from * Math.Pow(to / from, t)) / Rate;
                float envelope = Math.Min(1f, i / (float)AttackSamples) * (1f - t) * (1f - t);
                data[start + i] += (float)Math.Sin(phase) * gain * envelope;
            }
            return this;
        }

        /// <summary>
        /// Noise around a frequency, sliding to <paramref name="to"/> if given: a short one is the contact of two
        /// surfaces, a long one with <paramref name="swell"/> (rises then falls) is air or something sliding.
        /// </summary>
        public SoundSynth Noise(float at, float length, float centre, float gain = 1f, float to = 0f, bool swell = false)
        {
            int start = (int)(at * Rate), n = (int)(length * Rate);
            if (to <= 0f) to = centre;
            float low = 0f, band = 0f;
            for (int i = 0; i < n && start + i < data.Length; i++)
            {
                float t = i / (float)n;
                // State-variable band-pass filter.
                float f = Math.Min(MaxNoiseCentre, centre * (float)Math.Pow(to / centre, t));
                float k = 2f * (float)Math.Sin(Math.PI * f / Rate);
                float high = (float)random.NextDouble() * 2f - 1f - low - 0.9f * band;
                band += k * high;
                low += k * band;
                float envelope = swell ? (float)Math.Sin(Math.PI * t)
                                       : Math.Min(1f, i / 20f) * (float)Math.Exp(-6f * t) * (1f - t);
                data[start + i] += band * gain * envelope;
            }
            return this;
        }

        /// <summary>Steady sine over the whole sound (motor).</summary>
        public SoundSynth Tone(float frequency, float gain)
        {
            for (int i = 0; i < data.Length; i++) data[i] += (float)Math.Sin(2 * Math.PI * frequency * i / Rate) * gain;
            return this;
        }

        /// <summary>Samples of a one-shot: loudest one at <paramref name="peak"/>, silent end.</summary>
        public float[] Render(float peak = 0.9f)
        {
            int fade = Math.Min(data.Length, (int)(FadeOut * Rate));
            for (int i = 0; i < fade; i++) data[data.Length - 1 - i] *= i / (float)fade;
            return Normalized(data, peak);
        }

        /// <summary>Samples of a seamless loop, <paramref name="crossfade"/> seconds shorter: its end is blended into its start.</summary>
        public float[] RenderLoop(float crossfade, float peak = 0.9f)
        {
            int blend = (int)(crossfade * Rate), length = data.Length - blend;
            var loop = new float[length];
            Array.Copy(data, loop, length);
            for (int i = 0; i < blend; i++)
            {
                float t = i / (float)blend;
                loop[i] = data[i] * t + data[length + i] * (1f - t);
            }
            return Normalized(loop, peak);
        }

        static float[] Normalized(float[] samples, float peak)
        {
            float max = 1e-6f;
            foreach (var s in samples) max = Math.Max(max, Math.Abs(s));
            for (int i = 0; i < samples.Length; i++) samples[i] *= peak / max;
            return samples;
        }
    }
}
