using System.IO;
using NUnit.Framework;
using StepPlaza.Core;
using StepPlaza.Persistence;
using UnityEngine;

namespace StepPlaza.Tests
{
    public class StreakRulesTests
    {
        [TestCase(0, null, "2026-12-16", 1, TestName = "First visit starts a streak")]
        [TestCase(3, "2026-12-16", "2026-12-16", 3, TestName = "Same day keeps the streak")]
        [TestCase(3, "2026-12-15", "2026-12-16", 4, TestName = "Next day grows the streak")]
        [TestCase(5, "2026-12-10", "2026-12-16", 1, TestName = "A gap restarts the streak")]
        [TestCase(2, "2026-12-31", "2027-01-01", 3, TestName = "Works across a year boundary")]
        public void OnJoin(int current, string lastDay, string today, int expected)
        {
            Assert.AreEqual(expected, StreakRules.OnJoin(current, lastDay, today));
        }
    }

    public class BadgeTests
    {
        private const long Day1 = 1_797_400_000; // 2026-12-16 UTC
        private const long OneDay = 86_400;

        [Test]
        public void Steps_EarnFirstStepsThenMarathoner_EachOnce()
        {
            var roster = new PlayerRoster(colorCount: 4, maxOnlinePlayers: 4);
            var id = roster.Join("Sam", 1, Day1).Profile.Id;
            var earned = Badge.None;
            var events = 0;
            roster.BadgeEarned += (_, badge) => { earned |= badge; events++; };

            roster.AddWalkedSteps(id, 99);
            Assert.AreEqual(Badge.None, earned);

            roster.AddSimulatedSteps(id, 1);
            Assert.AreEqual(Badge.FirstSteps, earned);

            roster.AddWalkedSteps(id, 900);
            roster.AddWalkedSteps(id, 50);
            Assert.AreEqual(Badge.FirstSteps | Badge.Marathoner, earned);
            Assert.AreEqual(2, events, "Each badge is announced exactly once");
        }

        [Test]
        public void TenCoins_EarnCoinCollector()
        {
            var roster = new PlayerRoster(4, 4);
            var id = roster.Join("Sam", 1, Day1).Profile.Id;

            for (var i = 0; i < BadgeRules.CoinCollectorThreshold; i++)
            {
                roster.AddCoin(id, points: 10);
            }

            roster.TryGet(id, out var profile);
            Assert.AreEqual(100, profile.Score);
            Assert.AreEqual(10, profile.CoinsCollected);
            Assert.IsTrue((profile.Badges & Badge.CoinCollector) != 0);
        }

        [Test]
        public void ThreeDaysInARow_EarnRegular()
        {
            var roster = new PlayerRoster(4, 4);
            for (var day = 0; day < 3; day++)
            {
                roster.Join("Sam", 1, Day1 + day * OneDay);
                roster.TryLeave(1, Day1 + day * OneDay + 60, out _);
            }

            roster.TryGet("sam", out var profile);
            Assert.AreEqual(3, profile.StreakDays);
            Assert.IsTrue((profile.Badges & Badge.Regular) != 0);
        }
    }

    public class DailyChallengeTests
    {
        [Test]
        public void FillingTheBar_LevelsUp_AndNextGoalIsBigger()
        {
            var challenge = new DailyChallenge(baseGoal: 10, dayKey: "2026-12-16");
            var finished = new System.Collections.Generic.List<int>();
            challenge.LevelCompleted += (_, level) => finished.Add(level);

            challenge.AddSteps(6, "2026-12-16");
            challenge.AddSteps(6, "2026-12-16");

            CollectionAssert.AreEqual(new[] { 1 }, finished);
            Assert.AreEqual(2, challenge.Level);
            Assert.AreEqual(20, challenge.Goal);
            Assert.AreEqual(2, challenge.Progress, "extra steps carry over into the next level");
            Assert.AreEqual(12, challenge.StepsToday);
        }

        [Test]
        public void BigJump_CanFinishSeveralLevelsAtOnce()
        {
            var challenge = new DailyChallenge(baseGoal: 10, dayKey: "2026-12-16");
            var finished = new System.Collections.Generic.List<int>();
            challenge.LevelCompleted += (_, level) => finished.Add(level);

            challenge.AddSteps(35, "2026-12-16"); // 10 + 20 = level 3, 5 left over

            CollectionAssert.AreEqual(new[] { 1, 2 }, finished);
            Assert.AreEqual(3, challenge.Level);
            Assert.AreEqual(5, challenge.Progress);
        }

        [Test]
        public void NewDay_GoesBackToLevelOne()
        {
            var challenge = new DailyChallenge(baseGoal: 10, dayKey: "2026-12-16", level: 3, progress: 7, stepsToday: 37);

            challenge.AddSteps(2, "2026-12-17");

            Assert.AreEqual("2026-12-17", challenge.DayKey);
            Assert.AreEqual(1, challenge.Level);
            Assert.AreEqual(2, challenge.Progress);
            Assert.AreEqual(2, challenge.StepsToday);
        }
    }

    public class ProgressPersistenceTests
    {
        private string _path;

        [SetUp]
        public void SetUp() => _path = Path.Combine(Path.GetTempPath(), $"stepplaza-test-{System.Guid.NewGuid():N}.json");

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }

        [Test]
        public void RosterSavedToJson_IsRestoredWithAllStats_AndEveryoneOffline()
        {
            var roster = new PlayerRoster(4, 4);
            var sam = roster.Join("Sam", 1, 1_797_400_000).Profile;
            roster.AddWalkedSteps(sam.Id, 120);
            roster.AddSimulatedSteps(sam.Id, 4);
            roster.AddCoin(sam.Id, 10);
            roster.RecordPosition(sam.Id, new Vector3(1f, 0f, 2f));

            var repository = new JsonProgressRepository(_path);
            repository.Save(new ProgressSnapshot
            {
                players = roster.Capture(),
                challenge = new SavedChallenge { dayKey = "2026-12-16", progress = 124 }
            });

            var loaded = repository.Load();
            var restored = new PlayerRoster(4, 4);
            restored.Restore(loaded.players);

            Assert.IsTrue(restored.TryGet("sam", out var copy));
            Assert.AreEqual(124, copy.TotalSteps);
            Assert.AreEqual(4, copy.SimulatedSteps);
            Assert.AreEqual(1, copy.CoinsCollected);
            Assert.AreEqual(134, copy.Score, "124 steps + a 10 point coin");
            Assert.AreEqual(1, copy.StreakDays);
            Assert.AreEqual(sam.ColorIndex, copy.ColorIndex);
            Assert.IsTrue((copy.Badges & Badge.FirstSteps) != 0);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), copy.LastPosition);
            Assert.IsFalse(copy.IsOnline);
            Assert.AreEqual(124, loaded.challenge.progress);
        }

        [Test]
        public void MissingFile_LoadsEmptySnapshot()
        {
            var snapshot = new JsonProgressRepository(_path).Load();

            Assert.IsNotNull(snapshot);
            Assert.IsEmpty(snapshot.players);
        }
    }
}
