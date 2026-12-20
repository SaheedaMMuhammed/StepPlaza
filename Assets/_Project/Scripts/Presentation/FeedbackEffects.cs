using System;
using StepPlaza.Core;
using StepPlaza.Networking;
using UnityEngine;

namespace StepPlaza.Presentation
{
    // Sparkles and chimes for coins, badges, team level ups and the daily/weekly awards.
    // Sounds are generated in code.
    [RequireComponent(typeof(AudioSource))]
    public sealed class FeedbackEffects : MonoBehaviour
    {
        private const int SampleRate = 44100;

        [SerializeField] private AudioSource audioSource;
        [SerializeField] private Material sparkleMaterial;

        private WorldChannel _channel;
        private Func<string> _localPlayerName;
        private ParticleSystem _sparkles;
        private AudioClip _coinClip;
        private AudioClip _badgeClip;
        private AudioClip _goalClip;

        public void Initialize(WorldChannel channel, Func<string> localPlayerName)
        {
            _channel = channel;
            _localPlayerName = localPlayerName;
            _channel.CoinCollected += HandleCoinCollected;
            _channel.BadgeEarned += HandleBadgeEarned;
            _channel.TeamLevelUp += HandleTeamLevelUp;
            _channel.TopWalkerAwarded += HandleTopWalker;
            _channel.ChampionCrowned += HandleChampion;
        }

        private void Awake()
        {
            _coinClip = Chime("Coin", new[] { 988f, 1319f }, 0.09f);
            _badgeClip = Chime("Badge", new[] { 784f, 988f, 1175f, 1568f }, 0.1f);
            _goalClip = Chime("Goal", new[] { 523f, 659f, 784f, 1047f, 784f, 1047f }, 0.12f);
            _sparkles = CreateSparkles();
        }

        private void OnDestroy()
        {
            if (_channel == null)
            {
                return;
            }

            _channel.CoinCollected -= HandleCoinCollected;
            _channel.BadgeEarned -= HandleBadgeEarned;
            _channel.TeamLevelUp -= HandleTeamLevelUp;
            _channel.TopWalkerAwarded -= HandleTopWalker;
            _channel.ChampionCrowned -= HandleChampion;
        }

        private void HandleCoinCollected(Vector3 position, string playerName, int points)
        {
            _sparkles.transform.position = position;
            _sparkles.Emit(24);
            audioSource.PlayOneShot(_coinClip, IsLocal(playerName) ? 0.8f : 0.25f);
        }

        private void HandleBadgeEarned(string playerName, Badge badge)
        {
            if (IsLocal(playerName))
            {
                audioSource.PlayOneShot(_badgeClip, 0.8f);
            }
        }

        private void HandleTeamLevelUp(int level, int bonus) => audioSource.PlayOneShot(_goalClip, 0.8f);

        private void HandleTopWalker(string playerName, int steps) =>
            audioSource.PlayOneShot(_badgeClip, IsLocal(playerName) ? 0.8f : 0.3f);

        private void HandleChampion(string playerName, int steps, int bonus) => audioSource.PlayOneShot(_goalClip, 0.9f);

        private bool IsLocal(string playerName) =>
            string.Equals(playerName, _localPlayerName?.Invoke(), StringComparison.OrdinalIgnoreCase);

        private ParticleSystem CreateSparkles()
        {
            var go = new GameObject("Sparkles");
            go.transform.SetParent(transform, false);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.98f, 0.6f));
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = particles.emission;
            emission.enabled = false;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparkleMaterial;
            return particles;
        }

        // quick rising arpeggio of sine tones
        private static AudioClip Chime(string name, float[] notes, float noteSeconds)
        {
            var samplesPerNote = (int)(SampleRate * noteSeconds);
            var tail = SampleRate / 5;
            var data = new float[samplesPerNote * notes.Length + tail];

            for (var n = 0; n < notes.Length; n++)
            {
                var start = n * samplesPerNote;
                var length = samplesPerNote + tail;
                for (var i = 0; i < length && start + i < data.Length; i++)
                {
                    var t = (float)i / SampleRate;
                    var envelope = Mathf.Exp(-t * 9f) * Mathf.Min(1f, i / 200f);
                    data[start + i] += Mathf.Sin(2f * Mathf.PI * notes[n] * t) * envelope * 0.3f;
                }
            }

            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void Reset() => audioSource = GetComponent<AudioSource>();
    }
}
