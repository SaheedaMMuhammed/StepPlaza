using NUnit.Framework;
using StepPlaza.Core;

namespace StepPlaza.Tests
{
    public class JoinTargetTests
    {
        [TestCase("Sam's Plaza", false)]
        [TestCase("  Sam   Plaza ", true)]
        [TestCase("night_walkers-2", true)]
        public void RoomName_IsCleanedUp(string typed, bool valid)
        {
            Assert.AreEqual(valid, JoinTarget.TryParse(typed, out var target));
            if (valid)
            {
                Assert.AreEqual(JoinTargetKind.Room, target.Kind);
            }
        }

        [Test]
        public void RoomName_SpacesCollapsed()
        {
            JoinTarget.TryParse("  Sam   Plaza ", out var target);
            Assert.AreEqual("Sam Plaza", target.Value);
        }

        [TestCase("127.0.0.1")]
        [TestCase("192.168.1.23")]
        public void IPv4_IsAnAddress(string typed)
        {
            Assert.IsTrue(JoinTarget.TryParse(typed, out var target));
            Assert.AreEqual(JoinTargetKind.Address, target.Kind);
            Assert.AreEqual(typed, target.Value);
        }

        [Test]
        public void Localhost_MeansThisPc()
        {
            Assert.IsTrue(JoinTarget.TryParse("LocalHost", out var target));
            Assert.AreEqual(JoinTargetKind.Address, target.Kind);
            Assert.AreEqual("127.0.0.1", target.Value);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        [TestCase("ab")]
        [TestCase("12.3")]
        [TestCase("300.1.1.1")]
        [TestCase("room#1")]
        [TestCase("a room name that is far too long")]
        public void Junk_IsRejected(string typed)
        {
            Assert.IsFalse(JoinTarget.TryParse(typed, out _));
        }
    }

    public class RoomTests
    {
        [Test]
        public void RoomKey_IgnoresCase()
        {
            Assert.AreEqual(RoomRules.ToKey("Sam Plaza"), RoomRules.ToKey("sam plaza"));
        }

        [Test]
        public void Lock_WithPassword_OnlyAcceptsThatPassword()
        {
            var roomLock = new RoomLock();
            roomLock.Set("walk123");

            Assert.IsTrue(roomLock.HasPassword);
            Assert.IsTrue(roomLock.Accepts("walk123"));
            Assert.IsFalse(roomLock.Accepts("Walk123"), "passwords are case sensitive");
            Assert.IsFalse(roomLock.Accepts(""));
            Assert.IsFalse(roomLock.Accepts(null));
        }

        [Test]
        public void Lock_OpenRoom_AcceptsNoPassword()
        {
            var roomLock = new RoomLock();
            roomLock.Set("");

            Assert.IsFalse(roomLock.HasPassword);
            Assert.IsTrue(roomLock.Accepts(null));
            Assert.IsFalse(roomLock.Accepts("something"));
        }

        [TestCase("Sam", "walk123")]
        [TestCase("Sam", "")]
        [TestCase("Zoë", "pässwörd with spaces")]
        public void Payload_RoundTrips(string name, string password)
        {
            ConnectionPayload.Decode(ConnectionPayload.Encode(name, password), out var decodedName, out var decodedPassword);
            Assert.AreEqual(name, decodedName);
            Assert.AreEqual(password, decodedPassword);
        }

        [Test]
        public void Payload_Empty_GivesEmptyStrings()
        {
            ConnectionPayload.Decode(null, out var name, out var password);
            Assert.AreEqual("", name);
            Assert.AreEqual("", password);
        }

        [Test]
        public void Password_TooLongOrControlChars_IsInvalid()
        {
            Assert.IsTrue(RoomRules.IsValidPassword(""));
            Assert.IsTrue(RoomRules.IsValidPassword("walk 123!"));
            Assert.IsFalse(RoomRules.IsValidPassword(new string('x', RoomRules.MaxPasswordLength + 1)));
            Assert.IsFalse(RoomRules.IsValidPassword("tab\there"));
        }
    }
}
