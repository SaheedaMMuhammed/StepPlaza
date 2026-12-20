using System;

namespace StepPlaza.Core
{
    // Team step bar for the day. Every time it fills the team levels up and the next
    // goal is bigger (base, 2x base, 3x base...). Back to level 1 every UTC day.
    public sealed class DailyChallenge
    {
        public DailyChallenge(int baseGoal, string dayKey, int level = 1, int progress = 0, int stepsToday = 0)
        {
            BaseGoal = Math.Max(1, baseGoal);
            DayKey = dayKey;
            Level = Math.Max(1, level);
            Progress = Math.Clamp(progress, 0, Goal - 1);
            StepsToday = Math.Max(stepsToday, Progress);
        }

        public event Action<DailyChallenge> Changed;

        // level that was just finished
        public event Action<DailyChallenge, int> LevelCompleted;

        public int BaseGoal { get; }
        public string DayKey { get; private set; }
        public int Level { get; private set; }

        // steps into the current level
        public int Progress { get; private set; }

        public int StepsToday { get; private set; }
        public int Goal => BaseGoal * Level;

        public void Roll(string today)
        {
            if (DayKey == today)
            {
                return;
            }

            DayKey = today;
            Level = 1;
            Progress = 0;
            StepsToday = 0;
            Changed?.Invoke(this);
        }

        public void AddSteps(int steps, string today)
        {
            Roll(today);
            if (steps <= 0)
            {
                return;
            }

            StepsToday += steps;
            Progress += steps;

            var finished = 0;
            while (Progress >= Goal)
            {
                Progress -= Goal;
                Level++;
                finished++;
            }

            Changed?.Invoke(this);

            for (var i = finished; i > 0; i--)
            {
                LevelCompleted?.Invoke(this, Level - i);
            }
        }
    }
}
