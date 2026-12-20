using NUnit.Framework;
using StepPlaza.Core;
using UnityEngine;

namespace StepPlaza.Tests
{
    public class StepCounterTests
    {
        private static StepCounter NewCounter() => new(stepLength: 1f, maxSpeed: 10f);

        [Test]
        public void FirstSample_CountsNoSteps()
        {
            Assert.AreEqual(0, NewCounter().Sample(new Vector3(5f, 0f, 5f), time: 0f));
        }

        [Test]
        public void Distance_IsConvertedToWholeSteps_AndRemainderCarries()
        {
            var counter = NewCounter();
            counter.Sample(Vector3.zero, 0f);

            Assert.AreEqual(2, counter.Sample(new Vector3(2.5f, 0f, 0f), 1f));
            Assert.AreEqual(1, counter.Sample(new Vector3(3.0f, 0f, 0f), 2f), "0.5 carried + 0.5 new = 1 step");
        }

        [Test]
        public void VerticalMovement_IsIgnored()
        {
            var counter = NewCounter();
            counter.Sample(Vector3.zero, 0f);

            Assert.AreEqual(0, counter.Sample(new Vector3(0f, 5f, 0f), 1f));
        }

        [Test]
        public void DelayedBurst_AfterStandingStill_IsCountedInFull()
        {
            var counter = NewCounter();
            counter.Sample(Vector3.zero, 0f);
            counter.Sample(Vector3.zero, 0.5f); // no update arrived yet

            Assert.AreEqual(8, counter.Sample(new Vector3(8f, 0f, 0f), 1f), "8 m in 1 s is within 10 m/s");
        }

        [Test]
        public void MovementFasterThanMaxSpeed_IsCapped()
        {
            var counter = NewCounter();
            counter.Sample(Vector3.zero, 0f);

            Assert.AreEqual(2, counter.Sample(new Vector3(50f, 0f, 0f), 0.2f), "Only 10 m/s x 0.2 s = 2 m is credited");
        }

        [Test]
        public void JitteryMovement_AtWalkingSpeed_IsCountedInFull()
        {
            // 8 m/s average, but updates arrive unevenly: nothing, then a double-sized catch-up.
            var counter = NewCounter();
            counter.Sample(Vector3.zero, 0f);
            var steps = 0;
            var x = 0f;
            for (var i = 1; i <= 20; i++)
            {
                x += i % 2 == 0 ? 3.2f : 0f;
                steps += counter.Sample(new Vector3(x, 0f, 0f), i * 0.2f);
            }

            Assert.AreEqual(32, steps, "32 m travelled at 1 m per step");
        }

        [Test]
        public void SustainedSpeedHack_EarnsNoMoreThanMaxSpeed()
        {
            var counter = NewCounter();
            counter.Sample(Vector3.zero, 0f);
            var steps = 0;
            for (var i = 1; i <= 50; i++)
            {
                steps += counter.Sample(new Vector3(i * 10f, 0f, 0f), i * 0.2f); // 50 m/s for 10 s
            }

            Assert.LessOrEqual(steps, 100, "At most 10 m/s x 10 s");
        }
    }
}
