using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace VirtualMuseum.App.Tests
{
    public class FeedbackTests
    {
        [Test]
        public void EveryCueHasACleanSound([Values] Cue cue)
        {
            var samples = CuePalette.Get(cue).render();
            Assert.That(samples.All(s => !float.IsNaN(s) && Math.Abs(s) <= 1f), "no NaN, no clipping");
            Assert.That(samples.Max(s => Math.Abs(s)), Is.EqualTo(0.9f).Within(0.01f), "not silent, same peak for all");
            Assert.That(samples.Length, Is.LessThanOrEqualTo(CuePalette.HumLength * SoundSynth.Rate + 1));
            if (cue == Cue.ElevatorHum) return;
            Assert.That(Math.Abs(samples[0]), Is.LessThan(0.05f), "no pop at the start");
            Assert.That(Math.Abs(samples[^1]), Is.LessThan(0.01f), "no pop at the end");
        }

        [Test]
        public void VibrationsStayShortAndInRange([Values] Cue cue)
        {
            float end = 0f;
            foreach (var p in CuePalette.Get(cue).pulses)
            {
                Assert.That(p.amplitude, Is.InRange(0.05f, 1f));
                Assert.That(p.duration, Is.InRange(0.01f, 0.1f));
                Assert.That(p.delay, Is.GreaterThanOrEqualTo(end), "pulses in order, never overlapping");
                end = p.delay + p.duration;
            }
            Assert.That(end, Is.LessThan(0.35f));
        }

        [Test]
        public void AimingIsWeakerThanPressingAndPressingThanResults()
        {
            float Strongest(Cue c) => CuePalette.Get(c).pulses.Max(p => p.amplitude);
            Assert.That(Strongest(Cue.Hover), Is.LessThan(Strongest(Cue.Tick)));
            Assert.That(Strongest(Cue.Tick), Is.LessThan(Strongest(Cue.Grab)));
            Assert.That(Strongest(Cue.Grab), Is.LessThan(Strongest(Cue.Place)));
        }

        [Test]
        public void ElevatorHumLoopsWithoutAJump()
        {
            var s = CuePalette.Get(Cue.ElevatorHum).render();
            float largestStep = 0f;
            for (int i = 1; i < s.Length; i++) largestStep = Math.Max(largestStep, Math.Abs(s[i] - s[i - 1]));
            Assert.That(Math.Abs(s[0] - s[^1]), Is.LessThanOrEqualTo(largestStep * 1.05f));
        }

        [Test]
        public void OneActionGivesOneCue()
        {
            var gate = new CueGate();
            CueSpec select = CuePalette.Get(Cue.Select), grab = CuePalette.Get(Cue.Grab), place = CuePalette.Get(Cue.Place),
                    hover = CuePalette.Get(Cue.Hover), refuse = CuePalette.Get(Cue.Refuse);
            Assert.That(gate.Allow(select, 0f), Is.True, "fresh gate, even at time 0");
            Assert.That(gate.Allow(grab, 0.01f), Is.False, "same press");
            Assert.That(gate.Allow(place, 0.02f), Is.True, "a result is never lost to a lighter cue");
            Assert.That(gate.Allow(refuse, 0.02f), Is.False, "the first result wins");
            Assert.That(gate.Allow(hover, 0.2f), Is.False, "whatever shows up under the ray after an action");
            Assert.That(gate.Allow(hover, 0.5f), Is.True);
        }

        [Test]
        public void DraggingGivesTheMostImportantChange()
        {
            var cues = new DragCues();
            Assert.That(cues.Next(false, "a"), Is.Null, "first state");
            Assert.That(cues.Next(false, "a"), Is.Null, "nothing changed");
            Assert.That(cues.Next(false, "a", newCell: Vector3.right), Is.EqualTo(Cue.Tick));
            Assert.That(cues.Next(false, "a", newYaw: 15f, newCell: Vector3.zero), Is.EqualTo(Cue.Notch));
            Assert.That(cues.Next(false, "a", newYaw: 375f), Is.Null, "same angle");
            Assert.That(cues.Next(false, "a", true, 90f), Is.EqualTo(Cue.Snap));
            Assert.That(cues.Next(false, "b", false, 90f), Is.EqualTo(Cue.Enter));
            Assert.That(cues.Next(true, "a"), Is.EqualTo(Cue.Blocked));
            Assert.That(cues.Next(true, "a"), Is.Null, "refused is said once");
            Assert.That(cues.Next(false, "a"), Is.EqualTo(Cue.Freed));
            cues.Reset();
            Assert.That(cues.Next(true, "c"), Is.Null, "new drag");
        }
    }
}
