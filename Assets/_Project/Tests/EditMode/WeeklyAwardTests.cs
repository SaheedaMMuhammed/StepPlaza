using NUnit.Framework;
using StepPlaza.Core;

namespace StepPlaza.Tests
{
    public class WeekKeyTests
    {
        [TestCase("2026-12-14", "2026-12-14", TestName = "Monday is its own week")]
        [TestCase("2026-12-16", "2026-12-14", TestName = "Wednesday maps to Monday")]
        [TestCase("2026-12-20", "2026-12-14", TestName = "Sunday is still the same week")]
        [TestCase("2026-12-21", "2026-12-21", TestName = "Next Monday starts a new week")]
        [TestCase("2027-01-03", "2026-12-28", TestName = "Week across the new year")]
        public void WeekOf(string day, string expectedMonday)
        {
            Assert.AreEqual(expectedMonday, DayKeys.WeekOf(day));
        }

        [Test]
        public void WeekOf_BadKey_IsNull() => Assert.IsNull(DayKeys.WeekOf("not a day"));
    }

    public class DailyAndWeeklyAwardTests
    {
        private const long Day1 = 1_797_400_000; // Wed 2026-12-16 UTC

        private string _today;
        private PlayerRoster _roster;

        [SetUp]
        public void SetUp()
        {
            _today = "2026-12-16";
            _roster = new PlayerRoster(colorCount: 4, maxOnlinePlayers: 8, today: () => _today);
        }

        private string Join(string name, ulong client) => _roster.Join(name, client, Day1).Profile.Id;

        [Test]
        public void Steps_AreCountedPerDayAndPerWeek()
        {
            var sam = Join("Sam", 1);
            _roster.AddWalkedSteps(sam, 30);
            _roster.AddSimulatedSteps(sam, 2);

            _today = "2026-12-17";
            _roster.AddWalkedSteps(sam, 5);

            _roster.TryGet(sam, out var profile);
            Assert.AreEqual(5, profile.DaySteps, "day counter starts again on a new day");
            Assert.AreEqual(37, profile.WeekSteps);
            Assert.AreEqual(37, profile.TotalSteps);

            _today = "2026-12-21";
            _roster.StartPeriod(_today);
            Assert.AreEqual(0, profile.DaySteps);
            Assert.AreEqual(0, profile.WeekSteps, "week counter starts again on Monday");
            Assert.AreEqual(37, profile.TotalSteps, "lifetime steps are kept");
        }

        [Test]
        public void TopWalker_GoesToMostStepsThatDay_BadgeOnlyOnce()
        {
            var sam = Join("Sam", 1);
            var ana = Join("Ana", 2);
            var badges = 0;
            _roster.BadgeEarned += (_, badge) => { if (badge == Badge.TopWalker) badges++; };

            _roster.AddWalkedSteps(sam, 50);
            _roster.AddWalkedSteps(ana, 80);
            Assert.AreEqual("ana", _roster.AwardTopWalker("2026-12-16").Id);

            _today = "2026-12-17";
            _roster.AddWalkedSteps(ana, 10);
            Assert.AreEqual("ana", _roster.AwardTopWalker("2026-12-17").Id);

            _roster.TryGet(ana, out var winner);
            Assert.AreEqual(2, winner.TopWalkerDays);
            Assert.AreEqual(1, badges, "the badge is announced the first time only");
            Assert.IsTrue((winner.Badges & Badge.TopWalker) != 0);
        }

        [Test]
        public void TopWalker_NobodyWalked_NoWinner()
        {
            Join("Sam", 1);
            Assert.IsNull(_roster.AwardTopWalker("2026-12-16"));
        }

        [Test]
        public void TopWalker_Tie_GoesToHigherScore()
        {
            var sam = Join("Sam", 1);
            var ana = Join("Ana", 2);
            _roster.AddWalkedSteps(sam, 40);
            _roster.AddWalkedSteps(ana, 40);
            _roster.AddCoin(sam, 10);

            Assert.AreEqual("sam", _roster.AwardTopWalker("2026-12-16").Id);
        }

        [Test]
        public void WeeklyChampion_GetsCrownAndBadge_AndCrownMovesNextWeek()
        {
            var sam = Join("Sam", 1);
            var ana = Join("Ana", 2);
            _roster.AddWalkedSteps(sam, 300);
            _roster.AddWalkedSteps(ana, 100);

            var first = _roster.AwardWeeklyChampion("2026-12-14");
            Assert.AreEqual("sam", first.Id);
            Assert.IsTrue(first.IsChampion);
            Assert.AreEqual(1, first.ChampionWeeks);
            Assert.IsTrue((first.Badges & Badge.WeeklyChampion) != 0);

            _today = "2026-12-21";
            _roster.StartPeriod(_today);
            _roster.AddWalkedSteps(ana, 20);

            var second = _roster.AwardWeeklyChampion("2026-12-21");
            _roster.TryGet(sam, out var oldChampion);
            Assert.AreEqual("ana", second.Id);
            Assert.IsTrue(second.IsChampion);
            Assert.IsFalse(oldChampion.IsChampion, "only one crown at a time");
        }

        [Test]
        public void Steps_EarnPoints()
        {
            var sam = Join("Sam", 1);
            _roster.AddWalkedSteps(sam, 30);
            _roster.AddSimulatedSteps(sam, 2);

            _roster.TryGet(sam, out var profile);
            Assert.AreEqual(32, profile.Score);
        }

        [Test]
        public void WeeklyChampion_IsDecidedByPoints_SoCoinsCount()
        {
            var sam = Join("Sam", 1);
            var ana = Join("Ana", 2);
            _roster.AddWalkedSteps(sam, 300);
            _roster.AddWalkedSteps(ana, 200);
            for (var i = 0; i < 3; i++)
            {
                _roster.AddCoin(ana, 50);
            }

            Assert.AreEqual("ana", _roster.AwardWeeklyChampion("2026-12-14").Id, "350 points beats 300");
        }

        [Test]
        public void WeeklyChampion_QuietWeek_CrownIsRemoved()
        {
            var sam = Join("Sam", 1);
            _roster.AddWalkedSteps(sam, 10);
            _roster.AwardWeeklyChampion("2026-12-14");

            Assert.IsNull(_roster.AwardWeeklyChampion("2026-12-21"));
            _roster.TryGet(sam, out var profile);
            Assert.IsFalse(profile.IsChampion);
        }

        [Test]
        public void Monday_ResetsPointsAndWeekSteps_ChampionBonusCountsForNewWeek()
        {
            var sam = Join("Sam", 1);
            var ana = Join("Ana", 2);
            _today = "2026-12-20"; // Sunday
            _roster.AddWalkedSteps(sam, 300);
            _roster.AddWalkedSteps(ana, 100);
            _roster.AddCoin(sam, 10);
            _roster.AddCoin(ana, 10);

            _today = "2026-12-21"; // Monday
            var result = _roster.RollOver("2026-12-20", _today, championBonus: 500);

            _roster.TryGet(sam, out var champion);
            _roster.TryGet(ana, out var other);
            Assert.AreEqual("sam", result.Champion.Id);
            Assert.AreEqual(310, result.ChampionPoints, "last week's points are captured before the reset");
            Assert.AreEqual("sam", result.TopWalker.Id);
            Assert.AreEqual(300, result.TopWalkerSteps);
            Assert.AreEqual(500, champion.Score, "last week's 10 points are gone, the bonus is for this week");
            Assert.AreEqual(0, other.Score);
            Assert.AreEqual(0, champion.WeekSteps);
            Assert.AreEqual(300, champion.TotalSteps, "lifetime steps are kept");
            Assert.AreEqual(1, champion.CoinsCollected, "lifetime coins are kept");
            Assert.IsTrue(champion.IsChampion);
        }

        [Test]
        public void Monday_WithNoHeadStart_ClearsTheWholeLeaderboard()
        {
            var sam = Join("Sam", 1);
            var ana = Join("Ana", 2);
            _today = "2026-12-20"; // Sunday
            _roster.AddWalkedSteps(sam, 300);
            _roster.AddWalkedSteps(ana, 100);
            _roster.AddCoin(sam, 10);

            _today = "2026-12-21"; // Monday
            var result = _roster.RollOver("2026-12-20", _today, championBonus: 0);

            _roster.TryGet(sam, out var champion);
            _roster.TryGet(ana, out var other);
            Assert.AreEqual("sam", result.Champion.Id);
            Assert.IsTrue(champion.IsChampion, "the winner still gets the crown");
            Assert.AreEqual(0, champion.Score, "no head start: the champion starts the week at 0 too");
            Assert.AreEqual(0, other.Score);
            Assert.AreEqual(0, champion.WeekSteps);
            Assert.AreEqual(0, other.WeekSteps);
        }

        [Test]
        public void GameConfig_DefaultsToNoChampionHeadStart()
        {
            var config = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                Assert.AreEqual(0, config.WeeklyChampionBonusPoints, "the board should clear on Monday by default");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void MidWeek_RollOver_KeepsPoints()
        {
            var sam = Join("Sam", 1);
            _roster.AddCoin(sam, 10);

            _today = "2026-12-17";
            var result = _roster.RollOver("2026-12-16", _today, championBonus: 500);

            _roster.TryGet(sam, out var profile);
            Assert.IsNull(result.Champion);
            Assert.AreEqual(10, profile.Score);
        }

        [Test]
        public void CoinOnANewWeek_DoesNotAddToLastWeeksPoints()
        {
            var sam = Join("Sam", 1);
            _roster.AddCoin(sam, 10);

            _today = "2026-12-21";
            _roster.AddCoin(sam, 10);

            _roster.TryGet(sam, out var profile);
            Assert.AreEqual(10, profile.Score);
            Assert.AreEqual(2, profile.CoinsCollected);
        }

        [Test]
        public void TeamLevelBonus_OnlyForOnlinePlayers()
        {
            var sam = Join("Sam", 1);
            var ana = Join("Ana", 2);
            _roster.TryLeave(2, Day1 + 60, out _);

            _roster.AddScoreToOnline(25);

            _roster.TryGet(sam, out var online);
            _roster.TryGet(ana, out var offline);
            Assert.AreEqual(25, online.Score);
            Assert.AreEqual(0, offline.Score);
        }

        [Test]
        public void SaveAndRestore_KeepsAwardFields()
        {
            var sam = Join("Sam", 1);
            _roster.AddWalkedSteps(sam, 60);
            _roster.AwardTopWalker("2026-12-16");
            _roster.AwardWeeklyChampion("2026-12-14");

            var restored = new PlayerRoster(4, 8, () => _today);
            restored.Restore(_roster.Capture());
            restored.TryGet(sam, out var copy);

            Assert.AreEqual(60, copy.DaySteps);
            Assert.AreEqual(60, copy.WeekSteps);
            Assert.AreEqual("2026-12-14", copy.WeekKey);
            Assert.AreEqual(1, copy.TopWalkerDays);
            Assert.AreEqual(1, copy.ChampionWeeks);
            Assert.IsTrue(copy.IsChampion);
        }
    }
}
