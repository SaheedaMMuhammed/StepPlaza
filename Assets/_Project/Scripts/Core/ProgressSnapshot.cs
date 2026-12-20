using System;
using System.Collections.Generic;

namespace StepPlaza.Core
{
    // plain fields so JsonUtility can serialise it
    [Serializable]
    public sealed class ProgressSnapshot
    {
        public int version = 2;
        public List<SavedPlayer> players = new();
        public SavedChallenge challenge;

        // days skipped with the demo time skip, kept so the saved days stay consistent
        public int dayOffset;
    }

    [Serializable]
    public sealed class SavedPlayer
    {
        public string id;
        public string displayName;
        public int colorIndex;
        public int walkedSteps;
        public int simulatedSteps;
        public int score;
        public int coinsCollected;
        public int streakDays;
        public string lastPlayedDay;
        public int badges;
        public string dayKey;
        public int daySteps;
        public string weekKey;
        public int weekSteps;
        public int topWalkerDays;
        public int championWeeks;
        public bool isChampion;
        public long lastSeenUnixSeconds;
        public bool hasPosition;
        public float x;
        public float y;
        public float z;
    }

    [Serializable]
    public sealed class SavedChallenge
    {
        public string dayKey;
        public int level = 1;
        public int progress;
        public int stepsToday;
    }

    public interface IProgressRepository
    {
        // empty snapshot if nothing is saved yet
        ProgressSnapshot Load();

        void Save(ProgressSnapshot snapshot);
    }
}
