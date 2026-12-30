using System;
using System.Collections.Generic;

namespace VirtualMuseum.App
{
    /// <summary>Everything the user can be told by a sound and a vibration (see <see cref="CuePalette"/>).</summary>
    public enum Cue
    {
        // Aiming and dragging
        Hover, Tick, Notch, Snap, Enter, Blocked, Freed,
        // Pressing and holding
        Press, Key, Mode, Select, Deselect, Grab, Drop,
        // Results
        Place, Store, Create, Delete, Warn, Link, Unlink, Success, Refuse,
        // Gacha
        CrankNotch, CrankLocked, CrankDone, CapsuleRoll, CapsuleLand, CapsulePop,
        // Elevator
        LeverGrab, LeverNotch, LeverFire, LeverReturn, ElevatorHum, Hatch, Arrive,
        // Moving around
        Doorway, Teleport, Step, Turn,
    }

    /// <summary>One vibration of a cue: start (s), strength (0 to 1), length (s).</summary>
    public readonly struct Pulse
    {
        public readonly float delay, amplitude, duration;
        public Pulse(float delay, float amplitude, float duration) { this.delay = delay; this.amplitude = amplitude; this.duration = duration; }
    }

    /// <summary>How one cue sounds and feels.</summary>
    public sealed class CueSpec
    {
        /// <summary>0 = aiming / passing a step, 1 = pressing / holding, 2 = result. See <see cref="CueGate"/>.</summary>
        public int weight;
        /// <summary>Seconds during which an earlier cue of the same hand, as important or more, silences this one.</summary>
        public float interval = 0.06f;
        public float volume = 0.5f;
        /// <summary>Random pitch change (0.03 = 3 %): repeated knocks never sound like a machine. 0 for the melodic cues.</summary>
        public float jitter;
        public Pulse[] pulses = Array.Empty<Pulse>();
        /// <summary>Renders the samples (<see cref="SoundSynth.Rate"/>, mono).</summary>
        public Func<float[]> render;
    }

    /// <summary>
    /// The app's sound and vibration vocabulary, one entry per <see cref="Cue"/>. The rules that make it coherent:
    ///  - materials: wood = the plan and the controls, metal = machines (lever, crank), plastic = capsules and bin;
    ///  - melody: every note is in D major pentatonic. Rising = something is added (create, link, select), falling = something is
    ///    removed (delete, unlink, deselect); a low dull double knock = refused;
    ///  - strength follows the consequence: aiming is barely felt, a step is a tick, a result is a full knock;
    ///  - the vibration has the rhythm of the sound: a two-note sound is a double pulse.
    /// </summary>
    public static class CuePalette
    {
        const float A3 = 220f, D4 = 293.7f, A4 = 440f, D5 = 587.3f, E5 = 659.3f, FSharp5 = 740f, A5 = 880f, B5 = 987.8f,
                    D6 = 1174.7f, FSharp6 = 1480f, A6 = 1760f;

        public const float HumLength = 2f;

        public static CueSpec Get(Cue cue) => Specs[cue];

        static Pulse P(float delay, float amplitude, float duration) => new(delay, amplitude, duration);

        static CueSpec Spec(int weight, float volume, float jitter, Func<float[]> render, params Pulse[] pulses) =>
            new() { weight = weight, volume = volume, jitter = jitter, render = render, pulses = pulses };

        static CueSpec Every(this CueSpec spec, float interval) { spec.interval = interval; return spec; }

        static readonly Dictionary<Cue, CueSpec> Specs = new()
        {
            // ------------------------------------------------ aiming and dragging
            // Long interval: what appears under the ray right after an action is not a new thing being aimed at.
            [Cue.Hover] = Spec(0, 0.12f, 0.02f, () => new SoundSynth(0.05f).Strike(0, A6, Timbre.Wood).Render(),
                P(0, 0.12f, 0.01f)).Every(0.25f),
            [Cue.Tick] = Spec(0, 0.22f, 0.03f, () => new SoundSynth(0.06f).Strike(0, D6, Timbre.Wood).Noise(0, 0.008f, 5000, 0.5f).Render(),
                P(0, 0.2f, 0.01f)).Every(0.045f),
            [Cue.Notch] = Spec(0, 0.32f, 0.03f, () => new SoundSynth(0.08f).Strike(0, A5, Timbre.Wood).Strike(0.012f, FSharp6, Timbre.Wood, 0.6f)
                .Noise(0, 0.01f, 3500, 0.7f).Render(), P(0, 0.35f, 0.014f)).Every(0.045f),
            [Cue.Snap] = Spec(1, 0.45f, 0.02f, () => new SoundSynth(0.12f).Strike(0, D6, Timbre.Wood, 0.6f).Strike(0.02f, A4, Timbre.Wood)
                .Noise(0.02f, 0.015f, 1800, 0.8f).Render(), P(0, 0.55f, 0.02f)),
            [Cue.Enter] = Spec(0, 0.28f, 0f, () => new SoundSynth(0.16f).Strike(0, B5, Timbre.Marimba).Render(), P(0, 0.25f, 0.015f)),
            [Cue.Blocked] = Spec(1, 0.4f, 0f, () => new SoundSynth(0.14f).Glide(0, 330, 230, 0.13f).Strike(0, A3, Timbre.Wood, 0.8f).Render(),
                P(0, 0.4f, 0.045f)),
            [Cue.Freed] = Spec(1, 0.25f, 0f, () => new SoundSynth(0.12f).Strike(0, D5, Timbre.Marimba).Render(), P(0, 0.18f, 0.012f)),

            // ------------------------------------------------ pressing and holding
            [Cue.Press] = Spec(1, 0.4f, 0.02f, () => new SoundSynth(0.08f).Strike(0, D6, Timbre.Wood).Strike(0, D5, Timbre.Wood, 0.6f)
                .Noise(0, 0.01f, 3000, 0.8f).Render(), P(0, 0.4f, 0.016f)),
            [Cue.Key] = Spec(1, 0.3f, 0.06f, () => new SoundSynth(0.06f).Strike(0, 1050, Timbre.Plastic).Noise(0, 0.012f, 4200, 0.9f).Render(),
                P(0, 0.28f, 0.012f)),
            [Cue.Mode] = Spec(1, 0.4f, 0f, () => new SoundSynth(0.2f).Noise(0, 0.05f, 1500, 0.4f, 4000, true).Strike(0.03f, A5, Timbre.Marimba).Render(),
                P(0, 0.2f, 0.012f), P(0.03f, 0.45f, 0.016f)),
            [Cue.Select] = Spec(1, 0.42f, 0f, () => new SoundSynth(0.32f).Strike(0, A5, Timbre.Marimba, 0.8f).Strike(0.05f, D6, Timbre.Marimba).Render(),
                P(0, 0.35f, 0.016f), P(0.05f, 0.45f, 0.018f)),
            [Cue.Deselect] = Spec(1, 0.3f, 0f, () => new SoundSynth(0.28f).Strike(0, D6, Timbre.Marimba, 0.8f).Strike(0.05f, A5, Timbre.Marimba, 0.8f).Render(),
                P(0, 0.25f, 0.014f)),
            [Cue.Grab] = Spec(1, 0.45f, 0.03f, () => new SoundSynth(0.1f).Glide(0, 420, 280, 0.06f).Strike(0, A4, Timbre.Wood)
                .Noise(0, 0.02f, 1500, 0.6f).Render(), P(0, 0.5f, 0.025f)),
            [Cue.Drop] = Spec(1, 0.3f, 0.03f, () => new SoundSynth(0.1f).Glide(0, 300, 220, 0.07f).Noise(0, 0.02f, 1000, 0.6f).Render(),
                P(0, 0.22f, 0.018f)),

            // ------------------------------------------------ results
            [Cue.Place] = Spec(2, 0.8f, 0.02f, () => new SoundSynth(0.22f).Strike(0, D4, Timbre.Wood).Strike(0, D5, Timbre.Wood, 0.7f)
                .Glide(0, 260, 150, 0.09f, 0.8f).Noise(0, 0.025f, 1200, 0.9f).Strike(0.06f, A5, Timbre.Marimba, 0.25f).Render(),
                P(0, 0.75f, 0.03f), P(0.06f, 0.25f, 0.02f)),
            [Cue.Store] = Spec(2, 0.7f, 0.03f, () => new SoundSynth(0.26f).Strike(0, A3 * 1.2f, Timbre.Plastic).Strike(0.005f, 610, Timbre.Plastic, 0.6f)
                .Noise(0, 0.05f, 900, 0.9f).Strike(0.09f, 520, Timbre.Plastic, 0.35f).Strike(0.15f, 560, Timbre.Plastic, 0.15f).Render(),
                P(0, 0.6f, 0.03f), P(0.09f, 0.25f, 0.018f)),
            [Cue.Create] = Spec(2, 0.55f, 0f, () => new SoundSynth(0.6f).Strike(0, D5, Timbre.Marimba, 0.8f).Strike(0.07f, FSharp5, Timbre.Marimba, 0.8f)
                .Strike(0.14f, A5, Timbre.Marimba).Strike(0.14f, D6, Timbre.Bell, 0.2f).Render(),
                P(0, 0.35f, 0.02f), P(0.07f, 0.5f, 0.02f), P(0.14f, 0.75f, 0.035f)),
            [Cue.Delete] = Spec(2, 0.55f, 0f, () => new SoundSynth(0.45f).Strike(0, A5, Timbre.Marimba, 0.6f).Strike(0.07f, E5, Timbre.Marimba, 0.7f)
                .Noise(0.05f, 0.22f, 2500, 0.8f, 500).Strike(0.16f, A3, Timbre.Wood).Glide(0.16f, 300, 140, 0.12f).Render(),
                P(0, 0.35f, 0.02f), P(0.07f, 0.4f, 0.02f), P(0.16f, 0.8f, 0.05f)),
            [Cue.Warn] = Spec(2, 0.45f, 0f, () => new SoundSynth(0.35f).Strike(0, B5, Timbre.Marimba).Strike(0.12f, B5, Timbre.Marimba).Render(),
                P(0, 0.55f, 0.03f), P(0.12f, 0.55f, 0.03f)),
            [Cue.Link] = Spec(2, 0.5f, 0f, () => new SoundSynth(0.6f).Strike(0, D5, Timbre.Wood, 0.8f).Noise(0.06f, 0.012f, 4000, 0.8f)
                .Strike(0.06f, D6, Timbre.Bell, 0.7f).Strike(0.06f, A6, Timbre.Bell, 0.35f).Render(),
                P(0, 0.35f, 0.015f), P(0.06f, 0.75f, 0.03f)),
            [Cue.Unlink] = Spec(2, 0.45f, 0f, () => new SoundSynth(0.35f).Noise(0, 0.012f, 4000, 0.8f).Strike(0, D6, Timbre.Marimba, 0.8f)
                .Strike(0.07f, D5, Timbre.Marimba).Render(), P(0, 0.6f, 0.025f), P(0.07f, 0.25f, 0.015f)),
            [Cue.Success] = Spec(2, 0.45f, 0f, () => new SoundSynth(0.9f).Strike(0, A5, Timbre.Bell, 0.7f).Strike(0.09f, D6, Timbre.Bell, 0.8f)
                .Strike(0.18f, FSharp6, Timbre.Bell, 0.6f).Render(), P(0, 0.35f, 0.02f), P(0.09f, 0.45f, 0.02f), P(0.18f, 0.6f, 0.04f)),
            [Cue.Refuse] = Spec(2, 0.5f, 0f, () => new SoundSynth(0.26f).Strike(0, A3, Timbre.Wood).Glide(0, 300, 240, 0.08f)
                .Strike(0.1f, 185, Timbre.Wood).Glide(0.1f, 250, 190, 0.12f).Render(), P(0, 0.6f, 0.04f), P(0.1f, 0.6f, 0.06f)),

            // ------------------------------------------------ gacha
            [Cue.CrankNotch] = Spec(1, 0.45f, 0.02f, () => new SoundSynth(0.09f).Strike(0, 900, Timbre.Metal, 0.7f).Noise(0, 0.012f, 3200)
                .Strike(0.014f, 520, Timbre.Wood, 0.8f).Render(), P(0, 0.45f, 0.018f)).Every(0.03f),
            [Cue.CrankLocked] = Spec(1, 0.35f, 0.04f, () => new SoundSynth(0.09f).Strike(0, 310, Timbre.Wood).Noise(0, 0.02f, 900, 0.8f).Render(),
                P(0, 0.3f, 0.03f)).Every(0.18f),
            [Cue.CrankDone] = Spec(2, 0.6f, 0f, () => new SoundSynth(0.4f).Strike(0, 260, Timbre.Metal).Glide(0, 300, 160, 0.1f)
                .Noise(0, 0.03f, 1500).Strike(0.08f, 640, Timbre.Metal, 0.4f).Render(), P(0, 0.9f, 0.05f), P(0.08f, 0.4f, 0.03f)),
            [Cue.CapsuleRoll] = Spec(0, 0.4f, 0.03f, CapsuleRoll),
            [Cue.CapsuleLand] = Spec(0, 0.5f, 0.05f, () => new SoundSynth(0.14f).Strike(0, 520, Timbre.Plastic).Strike(0, 1240, Timbre.Plastic, 0.4f)
                .Noise(0, 0.015f, 2200, 0.7f).Render()),
            [Cue.CapsulePop] = Spec(2, 0.6f, 0f, () => new SoundSynth(0.75f).Glide(0, 340, 1150, 0.055f).Noise(0, 0.03f, 2600)
                .Strike(0.09f, D6, Timbre.Bell, 0.25f).Strike(0.15f, FSharp6, Timbre.Bell, 0.25f).Strike(0.21f, A6, Timbre.Bell, 0.3f).Render(),
                P(0, 0.95f, 0.03f), P(0.09f, 0.2f, 0.015f), P(0.15f, 0.25f, 0.015f), P(0.21f, 0.35f, 0.02f)),

            // ------------------------------------------------ elevator
            [Cue.LeverGrab] = Spec(1, 0.4f, 0.03f, () => new SoundSynth(0.14f).Strike(0, 480, Timbre.Metal).Noise(0, 0.015f, 1800, 0.8f).Render(),
                P(0, 0.55f, 0.025f)),
            [Cue.LeverNotch] = Spec(0, 0.4f, 0.02f, () => new SoundSynth(0.1f).Strike(0, 560, Timbre.Metal, 0.6f).Strike(0, 340, Timbre.Wood)
                .Noise(0, 0.012f, 2400, 0.8f).Render(), P(0, 0.4f, 0.018f)),
            [Cue.LeverFire] = Spec(2, 0.8f, 0f, () => new SoundSynth(0.7f).Strike(0, 196, Timbre.Metal).Strike(0, 415, Timbre.Metal, 0.6f)
                .Glide(0, 320, 120, 0.14f, 1.2f).Noise(0, 0.05f, 1100, 1.2f).Strike(0.11f, 300, Timbre.Metal, 0.35f).Render(),
                P(0, 1f, 0.08f), P(0.11f, 0.45f, 0.05f)),
            [Cue.LeverReturn] = Spec(1, 0.5f, 0.03f, () => new SoundSynth(0.22f).Strike(0, 360, Timbre.Metal).Glide(0, 280, 190, 0.07f)
                .Noise(0, 0.02f, 1500, 0.8f).Render()),
            [Cue.ElevatorHum] = Spec(0, 0.35f, 0f, () => new SoundSynth(HumLength + 0.25f).Tone(110, 0.5f).Tone(220, 0.35f).Tone(221.5f, 0.25f).Tone(330, 0.15f)
                .Tone(441, 0.07f).RenderLoop(0.25f)),
            [Cue.Hatch] = Spec(0, 0.5f, 0f, () => new SoundSynth(0.7f).Noise(0, 0.45f, 700, 1f, 1500, true).Strike(0.42f, 230, Timbre.Metal, 0.7f)
                .Noise(0.42f, 0.03f, 1200, 0.6f).Render()),
            [Cue.Arrive] = Spec(2, 0.4f, 0f, () => new SoundSynth(1.3f).Strike(0, A5, Timbre.Bell, 0.7f).Strike(0.16f, D5, Timbre.Bell).Render(),
                P(0, 0.35f, 0.025f), P(0.16f, 0.5f, 0.04f)),

            // ------------------------------------------------ moving around
            [Cue.Doorway] = Spec(2, 0.4f, 0f, () => new SoundSynth(0.5f).Noise(0, 0.5f, 400, 1f, 1600, true).Render(), P(0, 0.2f, 0.06f), P(0.1f, 0.3f, 0.05f)),
            [Cue.Teleport] = Spec(2, 0.45f, 0f, () => new SoundSynth(0.55f).Noise(0, 0.4f, 700, 0.8f, 3000, true).Strike(0, D5, Timbre.Marimba, 0.5f)
                .Strike(0.08f, A5, Timbre.Marimba, 0.5f).Render(), P(0, 0.4f, 0.02f), P(0.08f, 0.55f, 0.03f)),
            // No vibration: at two steps per second it would only be tiring.
            [Cue.Step] = Spec(0, 0.2f, 0.1f, () => new SoundSynth(0.16f).Glide(0, 260, 170, 0.07f).Strike(0, 240, Timbre.Wood, 0.6f).Noise(0, 0.03f, 700, 0.7f)
                .Noise(0.05f, 0.05f, 1500, 0.25f).Render()),
            [Cue.Turn] = Spec(1, 0.2f, 0.03f, () => new SoundSynth(0.11f).Noise(0, 0.11f, 1200, 1f, 2600, true).Render(), P(0, 0.2f, 0.012f)),
        };

        /// <summary>Knocks getting closer and louder: the capsule tumbles down the chute (0.45 s, GachaDispenser.dropDuration).</summary>
        static float[] CapsuleRoll()
        {
            var synth = new SoundSynth(0.46f);
            for (int i = 0; i < 9; i++)
            {
                float t = (float)Math.Sqrt(i / 9f); // falls faster and faster
                synth.Strike(t * 0.43f, 480 + 37 * (i * 5 % 7), Timbre.Plastic, 0.35f + 0.5f * t).Noise(t * 0.43f, 0.01f, 2000, 0.4f);
            }
            return synth.Render();
        }
    }
}
