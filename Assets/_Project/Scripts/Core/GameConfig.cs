using UnityEngine;

namespace StepPlaza.Core
{
    // all the tuning values in one place
    [CreateAssetMenu(menuName = "StepPlaza/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Connection")]
        [SerializeField] private string defaultAddress = "127.0.0.1";
        [SerializeField] private ushort defaultPort = 7777;
        [SerializeField, Min(1)] private int maxOnlinePlayers = 16;
        [SerializeField, Min(1)] private int reconnectAttempts = 10;
        [SerializeField, Min(0.5f)] private float reconnectIntervalSeconds = 3f;

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 5f;
        [SerializeField, Min(0.1f)] private float turnSpeedDegrees = 720f;
        [Tooltip("New players appear in a ring around the central fountain, between these distances.")]
        [SerializeField, Min(0f)] private float spawnInnerRadius = 5f;
        [SerializeField, Min(0f)] private float spawnOuterRadius = 9f;

        [Header("Activity")]
        [SerializeField, Min(0.1f)] private float stepLengthMeters = 0.7f;
        [SerializeField, Min(0.05f)] private float stepSampleIntervalSeconds = 0.2f;
        [Tooltip("Steps are credited up to MoveSpeed x this factor, to absorb network jitter but block speed cheats.")]
        [SerializeField, Min(1f)] private float stepSpeedTolerance = 1.3f;
        [SerializeField, Min(0f)] private float simulatedStepCooldownSeconds = 0.15f;

        [Header("Coins")]
        [SerializeField, Min(0)] private int coinCount = 12;
        [Tooltip("Worth about 7 seconds of walking, so a detour for a coin pays off.")]
        [SerializeField, Min(1)] private int coinPoints = 50;
        [SerializeField, Min(0.5f)] private float coinPickupRadius = 1.2f;
        [SerializeField, Min(0f)] private float coinRespawnSeconds = 3f;
        [Tooltip("Coins appear between these distances from the centre (outside the fountain, inside the walls).")]
        [SerializeField, Min(0f)] private float coinInnerRadius = 4.5f;
        [SerializeField, Min(1f)] private float coinOuterRadius = 18f;

        [Header("Engagement")]
        [Tooltip("Team level 1 goal. Level 2 needs 2x this, level 3 3x, and so on.")]
        [SerializeField, Min(1)] private int dailyTeamGoalSteps = 500;
        [Tooltip("Points for every step, walked or from the button.")]
        [SerializeField, Min(0)] private int pointsPerStep = 1;
        [Tooltip("Points for every online player when the team levels up.")]
        [SerializeField, Min(0)] private int teamLevelBonusPoints = 100;
        [Tooltip("Optional head start for last week's champion, added after the Monday reset. 0 = everyone starts the week at 0 points.")]
        [SerializeField, Min(0)] private int weeklyChampionBonusPoints = 0;
        [SerializeField, Min(1f)] private float autosaveIntervalSeconds = 5f;

        [Header("Players")]
        [SerializeField] private Color[] playerColors =
        {
            new(0.95f, 0.36f, 0.33f),
            new(0.26f, 0.62f, 0.96f),
            new(0.37f, 0.80f, 0.45f),
            new(0.98f, 0.76f, 0.25f),
            new(0.70f, 0.45f, 0.93f),
            new(0.98f, 0.55f, 0.20f),
            new(0.25f, 0.82f, 0.80f),
            new(0.94f, 0.45f, 0.72f)
        };

        public string DefaultAddress => defaultAddress;
        public ushort DefaultPort => defaultPort;
        public int MaxOnlinePlayers => maxOnlinePlayers;
        public int ReconnectAttempts => reconnectAttempts;
        public float ReconnectIntervalSeconds => reconnectIntervalSeconds;

        public float MoveSpeed => moveSpeed;
        public float TurnSpeedDegrees => turnSpeedDegrees;
        public float SpawnInnerRadius => spawnInnerRadius;
        public float SpawnOuterRadius => Mathf.Max(spawnInnerRadius, spawnOuterRadius);

        public float StepLengthMeters => stepLengthMeters;
        public float StepSampleIntervalSeconds => stepSampleIntervalSeconds;
        public float MaxCreditedSpeed => moveSpeed * stepSpeedTolerance;
        public float SimulatedStepCooldownSeconds => simulatedStepCooldownSeconds;

        public int CoinCount => coinCount;
        public int CoinPoints => coinPoints;
        public float CoinPickupRadius => coinPickupRadius;
        public float CoinRespawnSeconds => coinRespawnSeconds;
        public float CoinInnerRadius => coinInnerRadius;
        public float CoinOuterRadius => Mathf.Max(coinInnerRadius, coinOuterRadius);

        public int DailyTeamGoalSteps => dailyTeamGoalSteps;
        public int PointsPerStep => pointsPerStep;
        public int TeamLevelBonusPoints => teamLevelBonusPoints;
        public int WeeklyChampionBonusPoints => weeklyChampionBonusPoints;
        public float AutosaveIntervalSeconds => autosaveIntervalSeconds;

        public int ColorCount => playerColors.Length;

        public Color GetPlayerColor(int index) =>
            playerColors.Length == 0 ? Color.white : playerColors[Mathf.Abs(index) % playerColors.Length];
    }
}
