using NUnit.Framework;
using StepPlaza.Core;

namespace StepPlaza.Tests
{
    public class LeaderboardRankerTests
    {
        private static LeaderboardEntry Entry(string name, int walked, int simulated = 0, int score = 0) =>
            new(name.ToLowerInvariant(), name, 0, walked, simulated, score, isOnline: true);

        [Test]
        public void Rank_OrdersByPoints_ThenTotalSteps_ThenName()
        {
            var ranked = LeaderboardRanker.Rank(new[]
            {
                Entry("Cleo", walked: 10, score: 5),
                Entry("Ana", walked: 50),
                Entry("Bo", walked: 5, simulated: 5, score: 9),
                Entry("Ali", walked: 10, score: 5),
                Entry("Dev", walked: 2, score: 5)
            });

            CollectionAssert.AreEqual(
                new[] { "Bo", "Ali", "Cleo", "Dev", "Ana" },
                new[] { ranked[0].DisplayName, ranked[1].DisplayName, ranked[2].DisplayName, ranked[3].DisplayName, ranked[4].DisplayName });
        }

        [Test]
        public void Rank_ThisWeeksPointsComeFirst_SoCoinsCanBeatSteps()
        {
            var ranked = LeaderboardRanker.Rank(new[]
            {
                new LeaderboardEntry("walker", "Walker", 0, 5000, 0, 300, true, weekSteps: 300),
                new LeaderboardEntry("hunter", "Hunter", 0, 200, 0, 350, true, weekSteps: 200)
            });

            Assert.AreEqual("Hunter", ranked[0].DisplayName, "200 steps + 3 coins beats 300 steps");
        }

        [Test]
        public void TeamTotal_SumsWalkedAndSimulatedSteps()
        {
            Assert.AreEqual(23, LeaderboardRanker.TeamTotalSteps(new[] { Entry("A", 10, 3), Entry("B", 10) }));
        }
    }

    public class LaunchOptionsTests
    {
        [Test]
        public void Parse_ReadsModeNameAddressAndPort()
        {
            var options = LaunchOptions.Parse(new[] { "Game.exe", "-client", "-name", "Sam", "-ip", "10.0.0.5", "-port", "9000" });

            Assert.AreEqual(LaunchMode.Client, options.Mode);
            Assert.AreEqual("Sam", options.PlayerName);
            Assert.AreEqual("10.0.0.5", options.Address);
            Assert.AreEqual((ushort)9000, options.Port);
        }

        [Test]
        public void Parse_NoArguments_DefaultsToMenu()
        {
            var options = LaunchOptions.Parse(new[] { "Game.exe" });
            Assert.AreEqual(LaunchMode.Menu, options.Mode);
            Assert.IsFalse(options.DevTools, "time skip is off unless asked for");
            Assert.IsNull(options.Room, "command line games are direct by IP unless a room is given");
            Assert.IsNull(options.Password);
        }

        [Test]
        public void Parse_RoomAndPassword()
        {
            var options = LaunchOptions.Parse(new[] { "Game.exe", "-host", "-room", "Sam Plaza", "-password", "walk123" });

            Assert.AreEqual(LaunchMode.Host, options.Mode);
            Assert.AreEqual("Sam Plaza", options.Room);
            Assert.AreEqual("walk123", options.Password);
        }

        [Test]
        public void Parse_DevToolsFlag()
        {
            Assert.IsTrue(LaunchOptions.Parse(new[] { "Game.exe", "-server", "-devtools" }).DevTools);
        }
    }
}
