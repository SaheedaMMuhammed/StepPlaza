using System.Collections.Generic;
using NUnit.Framework;
using StepPlaza.Core;
using UnityEngine;

namespace StepPlaza.Tests
{
    public class PlayerRosterTests
    {
        private const long Now = 1_700_000_000;
        private PlayerRoster _roster;

        [SetUp]
        public void SetUp() => _roster = new PlayerRoster(colorCount: 4, maxOnlinePlayers: 8);

        [Test]
        public void Join_NewPlayer_IsOnlineAndNotReturning()
        {
            var result = _roster.Join("Sam", clientId: 1, Now);

            Assert.IsTrue(result.Accepted);
            Assert.IsFalse(result.IsReturning);
            Assert.IsTrue(result.Profile.IsOnline);
            Assert.AreEqual("sam", result.Profile.Id);
        }

        [Test]
        public void Rejoin_RestoresStatsColourAndPosition()
        {
            var first = _roster.Join("Sam", clientId: 1, Now).Profile;
            _roster.AddWalkedSteps(first.Id, 40);
            _roster.AddSimulatedSteps(first.Id, 5);
            _roster.AddScore(first.Id, 20);
            _roster.RecordPosition(first.Id, new Vector3(3f, 0f, 4f));
            var colour = first.ColorIndex;

            _roster.TryLeave(clientId: 1, Now + 10, out _);
            var rejoin = _roster.Join("SAM", clientId: 7, Now + 20);

            Assert.IsTrue(rejoin.Accepted);
            Assert.IsTrue(rejoin.IsReturning);
            Assert.AreSame(first, rejoin.Profile);
            Assert.AreEqual(45, rejoin.Profile.TotalSteps);
            Assert.AreEqual(65, rejoin.Profile.Score, "45 steps + 20 points");
            Assert.AreEqual(colour, rejoin.Profile.ColorIndex);
            Assert.AreEqual(new Vector3(3f, 0f, 4f), rejoin.Profile.LastPosition);
            Assert.AreEqual(7UL, rejoin.Profile.ClientId);
        }

        [Test]
        public void Leave_KeepsProfileButMarksOffline()
        {
            _roster.Join("Sam", clientId: 1, Now);

            Assert.IsTrue(_roster.TryLeave(clientId: 1, Now + 5, out var profile));
            Assert.IsFalse(profile.IsOnline);
            Assert.AreEqual(Now + 5, profile.LastSeenUnixSeconds);
            Assert.AreEqual(0, _roster.OnlineCount);
            Assert.IsTrue(_roster.TryGet("sam", out _));
        }

        [Test]
        public void Join_SameNameWhileOnline_IsRejected()
        {
            _roster.Join("Sam", clientId: 1, Now);

            var duplicate = _roster.Join("sam", clientId: 2, Now);

            Assert.IsFalse(duplicate.Accepted);
            Assert.AreEqual(JoinRejection.NameAlreadyOnline, duplicate.Rejection);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        public void Join_BlankName_IsRejected(string name)
        {
            Assert.AreEqual(JoinRejection.InvalidName, _roster.Join(name, clientId: 1, Now).Rejection);
        }

        [Test]
        public void Join_WhenFull_IsRejected()
        {
            var small = new PlayerRoster(colorCount: 4, maxOnlinePlayers: 1);
            small.Join("A", clientId: 1, Now);

            Assert.AreEqual(JoinRejection.ServerFull, small.Join("B", clientId: 2, Now).Rejection);
        }

        [Test]
        public void OnlinePlayers_GetDistinctColours()
        {
            var colours = new HashSet<int>();
            foreach (var (name, id) in new[] { ("A", 1UL), ("B", 2UL), ("C", 3UL), ("D", 4UL) })
            {
                colours.Add(_roster.Join(name, id, Now).Profile.ColorIndex);
            }

            Assert.AreEqual(4, colours.Count);
        }

        [Test]
        public void StatChanges_RaiseProfileChanged()
        {
            var id = _roster.Join("Sam", clientId: 1, Now).Profile.Id;
            var raised = 0;
            _roster.ProfileChanged += _ => raised++;

            _roster.AddWalkedSteps(id, 3);
            _roster.AddScore(id, 0); // no-op: zero amounts are ignored

            Assert.AreEqual(1, raised);
        }
    }
}
