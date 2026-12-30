using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VirtualMuseum.App
{
    /// <summary>
    /// The only way the app makes a sound or vibrates a controller: <see cref="Play"/> a <see cref="Cue"/> and the hand that
    /// acts gets its vibration while its sound comes from that hand (or from the object, when a position is given).
    /// The cues are described in <see cref="CuePalette"/>; <see cref="CueGate"/> keeps one cue per action.
    /// <see cref="PlayAt"/> is for what happens in the world on its own (a capsule landing): sound only.
    /// Creates itself on first use; every sound is rendered then (<see cref="Warm"/> does it when the scene starts).
    /// Does nothing outside play mode.
    /// </summary>
    public sealed class Feedback : MonoBehaviour
    {
        const int Voices = 10;

        static Feedback instance;

        /// <summary>
        /// Hand of the action in progress, set by whoever receives the input (<see cref="TriggerRouter"/>,
        /// <see cref="DragHandle"/>...): cues played further down, where the hand is not known, go to it.
        /// </summary>
        public static InteractorHandedness Hand { get; set; } = InteractorHandedness.Right;

        readonly Dictionary<Cue, AudioClip> clips = new();
        readonly Dictionary<InteractorHandedness, CueGate> gates = new();
        readonly Dictionary<InteractorHandedness, Transform> hands = new();
        readonly List<(float time, InteractorHandedness hand, float amplitude, float duration)> pending = new();
        readonly AudioSource[] voices = new AudioSource[Voices];
        int nextVoice;

        // Enter play mode without domain reload: statics outlive the session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            Hand = InteractorHandedness.Right;
        }

        static Feedback Instance
        {
            get
            {
                if (instance == null && Application.isPlaying) instance = new GameObject("Feedback").AddComponent<Feedback>();
                return instance;
            }
        }

        /// <summary>Render every sound now rather than during the first action.</summary>
        public static void Warm() => _ = Instance;

        /// <summary>Where a hand is, for the cues heard from it.</summary>
        public static void Register(InteractorHandedness hand, Transform where)
        {
            if (Instance != null) instance.hands[hand] = where;
        }

        // ---------------------------------------------------------------- playing

        /// <param name="hand">Hand that vibrates; null = <see cref="Hand"/>.</param>
        /// <param name="at">Where the sound comes from; null = the hand.</param>
        /// <param name="pitch">1 = as designed; e.g. rises with the value of a slider.</param>
        /// <param name="strength">Scales the volume and the vibration.</param>
        public static void Play(Cue cue, InteractorHandedness? hand = null, Vector3? at = null, float pitch = 1f, float strength = 1f)
        {
            var player = Instance;
            if (player == null) return;
            var h = hand ?? Hand;
            var spec = CuePalette.Get(cue);
            if (!player.gates.TryGetValue(h, out var gate)) player.gates[h] = gate = new CueGate();
            if (!gate.Allow(spec, Time.unscaledTime)) return;
            if (at == null && player.hands.TryGetValue(h, out var where) && where != null) at = where.position;
            player.Sound(cue, spec, at, pitch, strength);
            player.Vibrate(spec, h, strength);
        }

        /// <summary>Something that happens to the whole user (arrival, door): sound around them, both hands vibrate.</summary>
        public static void PlayBoth(Cue cue)
        {
            var player = Instance;
            if (player == null) return;
            var spec = CuePalette.Get(cue);
            player.Sound(cue, spec, null, 1f, 1f);
            player.Vibrate(spec, InteractorHandedness.Left, 1f);
            player.Vibrate(spec, InteractorHandedness.Right, 1f);
        }

        /// <summary>Sound of an object, no vibration.</summary>
        public static void PlayAt(Cue cue, Vector3 at, float strength = 1f, float pitch = 1f)
        {
            var player = Instance;
            if (player != null) player.Sound(cue, CuePalette.Get(cue), at, pitch, strength);
        }

        /// <summary>Raw vibration of both hands, for a continuous shaking renewed by the caller (elevator).</summary>
        public static void Rumble(float amplitude, float duration)
        {
            Send(InteractorHandedness.Left, amplitude, duration);
            Send(InteractorHandedness.Right, amplitude, duration);
        }

        /// <summary>Start a looping sound around the user, silent at first: the caller drives its volume and pitch, then destroys its object.</summary>
        public static AudioSource Loop(Cue cue)
        {
            var player = Instance;
            if (player == null) return null;
            var source = player.NewSource(cue + " (loop)");
            source.clip = player.clips[cue];
            source.loop = true;
            source.volume = 0f;
            source.spatialBlend = 0f;
            source.Play();
            return source;
        }

        // ---------------------------------------------------------------- engine

        void Awake()
        {
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
            {
                var samples = CuePalette.Get(cue).render();
                var clip = AudioClip.Create(cue.ToString(), samples.Length, 1, SoundSynth.Rate, false);
                clip.SetData(samples, 0);
                clips[cue] = clip;
            }
            for (int i = 0; i < Voices; i++) voices[i] = NewSource("Voice " + i);
        }

        void OnDestroy()
        {
            foreach (var clip in clips.Values) Destroy(clip);
        }

        AudioSource NewSource(string sourceName)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0f; // voices jump from place to place
            source.minDistance = 1f;  // full volume within arm's reach
            source.maxDistance = 20f;
            source.spread = 60f;      // a sound in one hand is not heard by one ear only
            return source;
        }

        void Sound(Cue cue, CueSpec spec, Vector3? at, float pitch, float strength)
        {
            var source = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            source.Stop();
            source.clip = clips[cue];
            source.volume = Mathf.Clamp01(spec.volume * strength);
            source.pitch = pitch * (1f + UnityEngine.Random.Range(-spec.jitter, spec.jitter));
            source.spatialBlend = at.HasValue ? 0.85f : 0f;
            if (at.HasValue) source.transform.position = at.Value;
            source.Play();
        }

        void Vibrate(CueSpec spec, InteractorHandedness hand, float strength)
        {
            if (spec.pulses.Length == 0) return;
            pending.RemoveAll(p => p.hand == hand); // the new cue replaces the end of the previous one
            foreach (var pulse in spec.pulses)
            {
                float amplitude = Mathf.Clamp01(pulse.amplitude * strength);
                if (pulse.delay <= 0f) Send(hand, amplitude, pulse.duration);
                else pending.Add((Time.unscaledTime + pulse.delay, hand, amplitude, pulse.duration));
            }
        }

        void Update()
        {
            for (int i = 0; i < pending.Count; i++)
            {
                var p = pending[i];
                if (Time.unscaledTime < p.time) continue;
                Send(p.hand, p.amplitude, p.duration);
                pending.RemoveAt(i--);
            }
        }

        static void Send(InteractorHandedness hand, float amplitude, float duration)
        {
            if (hand == InteractorHandedness.None) return;
            HapticsUtility.SendHapticImpulse(amplitude, duration,
                hand == InteractorHandedness.Left ? HapticsUtility.Controller.Left : HapticsUtility.Controller.Right);
        }
    }
}
