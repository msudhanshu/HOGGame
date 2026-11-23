using System;
using System.Collections.Generic;

namespace Game.Core.Pipe
{
    /// <summary>Tuning for one endless pipe dive. Plain data so levels can serialise it.</summary>
    [Serializable]
    public sealed class PipeSettings
    {
        public float BaseSpeed = 5f;
        public float MaxSpeed = 13f;
        /// <summary>Speed gained per second of play until MaxSpeed.</summary>
        public float RampPerSecond = 0.07f;
        public int Lives = 3;

        /// <summary>Metres ahead of the camera that new things appear.</summary>
        public float SpawnAhead = 70f;
        /// <summary>Metres behind the camera before a spawn is dropped.</summary>
        public float DespawnBehind = 6f;
        /// <summary>Distance between spawns at base speed and at max speed (denser as it gets faster).</summary>
        public float SpacingEasy = 6.5f;
        public float SpacingHard = 3.2f;

        /// <summary>Share of spawns that are the current target, easy to hard.</summary>
        public float TargetShareEasy = 0.4f;
        public float TargetShareHard = 0.25f;
        /// <summary>A target is guaranteed at least once per this many spawns.</summary>
        public int MaxSpawnsWithoutTarget = 5;

        public int HitsPerTarget = 4;
        public float MaxSecondsPerTarget = 22f;

        public float PipeRadius = 1.6f;
        public float RingMin = 2.8f;
        public float RingMax = 6.5f;

        public int HitScore = 100;
        public int StreakBonus = 10;
        public int MaxStreakBonusSteps = 10;
    }

    public sealed class PipeSpawn
    {
        public int Id;
        public int Species;
        /// <summary>Absolute distance along the (unrolled, endless) path.</summary>
        public float Arc;
        /// <summary>Angle around the pipe in radians.</summary>
        public float Angle;
        /// <summary>Distance from the centre line.</summary>
        public float Radius;
        public float Scale;
        /// <summary>Swim speed along the path (m/s, signed).</summary>
        public float Drift;
        public bool Resolved;
    }

    public enum PipeTapKind
    {
        /// <summary>Nothing under the tap.</summary>
        Empty,
        Hit,
        Decoy,
    }

    public struct PipeTapResult
    {
        public PipeTapKind Kind;
        public int Delta;
        public bool LostLife;
        public bool Over;
    }

    /// <summary>
    /// Rules of Pipe Dive: the camera rides forever; things drift past; tap the current target, avoid the rest.
    /// Deterministic for a seed. No rendering here.
    /// </summary>
    public sealed class PipeSession
    {
        readonly PipeSettings _s;
        readonly int _speciesCount;
        readonly Random _rng;
        readonly List<PipeSpawn> _active = new List<PipeSpawn>();
        float _nextSpawnArc;
        int _nextId = 1;
        int _sinceTarget;
        int _hitsThisTarget;
        float _targetAge;

        public PipeSession(PipeSettings settings, int speciesCount, int seed)
        {
            _s = settings ?? new PipeSettings();
            _speciesCount = Math.Max(2, speciesCount);
            _rng = new Random(seed);
            Lives = _s.Lives;
            Speed = _s.BaseSpeed;
            TargetSpecies = _rng.Next(_speciesCount);
            _nextSpawnArc = _s.SpawnAhead * 0.6f;
        }

        public event Action<PipeSpawn> Spawned;
        public event Action<PipeSpawn> Removed;
        /// <summary>A target drifted past unclaimed (streak resets; no life lost).</summary>
        public event Action<PipeSpawn> Missed;
        public event Action<int> TargetChanged;
        public event Action Over;

        public PipeSettings Settings => _s;
        public IReadOnlyList<PipeSpawn> Active => _active;
        public float Travelled { get; private set; }
        public float Elapsed { get; private set; }
        public float Speed { get; private set; }
        public int Lives { get; private set; }
        public int Score { get; private set; }
        public int Streak { get; private set; }
        public int BestStreak { get; private set; }
        public int Hits { get; private set; }
        public int TargetSpecies { get; private set; }
        public bool IsOver { get; private set; }
        /// <summary>0 at the start, 1 once at max speed.</summary>
        public float Difficulty => _s.MaxSpeed > _s.BaseSpeed ? Clamp01((Speed - _s.BaseSpeed) / (_s.MaxSpeed - _s.BaseSpeed)) : 1f;

        public void Tick(float dt)
        {
            if (IsOver || dt <= 0f) return;
            Elapsed += dt;
            _targetAge += dt;
            Speed = Math.Min(_s.MaxSpeed, _s.BaseSpeed + _s.RampPerSecond * Elapsed);
            Travelled += Speed * dt;

            while (Travelled + _s.SpawnAhead >= _nextSpawnArc)
            {
                Spawn(_nextSpawnArc);
                var spacing = Lerp(_s.SpacingEasy, _s.SpacingHard, Difficulty);
                _nextSpawnArc += spacing * (0.7f + 0.6f * (float)_rng.NextDouble());
            }

            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var sp = _active[i];
                if (sp.Arc > Travelled - _s.DespawnBehind) continue;
                _active.RemoveAt(i);
                if (!sp.Resolved && sp.Species == TargetSpecies)
                {
                    Streak = 0;
                    Missed?.Invoke(sp);
                }
                Removed?.Invoke(sp);
            }

            if (_targetAge >= _s.MaxSecondsPerTarget) NextTarget();
        }

        public PipeTapResult Tap(int spawnId)
        {
            var result = new PipeTapResult { Kind = PipeTapKind.Empty };
            if (IsOver) return result;
            PipeSpawn sp = null;
            foreach (var a in _active)
                if (a.Id == spawnId && !a.Resolved) { sp = a; break; }
            if (sp == null) return result;

            sp.Resolved = true;
            if (sp.Species == TargetSpecies)
            {
                Streak++;
                if (Streak > BestStreak) BestStreak = Streak;
                Hits++;
                var bonus = Math.Min(Streak - 1, _s.MaxStreakBonusSteps) * _s.StreakBonus;
                result.Kind = PipeTapKind.Hit;
                result.Delta = _s.HitScore + bonus;
                Score += result.Delta;
                if (++_hitsThisTarget >= _s.HitsPerTarget) NextTarget();
            }
            else
            {
                Streak = 0;
                Lives--;
                result.Kind = PipeTapKind.Decoy;
                result.LostLife = true;
                if (Lives <= 0)
                {
                    Lives = 0;
                    IsOver = true;
                    result.Over = true;
                    Over?.Invoke();
                }
            }
            return result;
        }

        void NextTarget()
        {
            int next;
            do next = _rng.Next(_speciesCount); while (next == TargetSpecies);
            TargetSpecies = next;
            _hitsThisTarget = 0;
            _targetAge = 0f;
            _sinceTarget = _s.MaxSpawnsWithoutTarget; // make the new target show up soon
            TargetChanged?.Invoke(next);
        }

        void Spawn(float arc)
        {
            var share = Lerp(_s.TargetShareEasy, _s.TargetShareHard, Difficulty);
            var isTarget = _sinceTarget >= _s.MaxSpawnsWithoutTarget || _rng.NextDouble() < share;
            int species;
            if (isTarget)
            {
                species = TargetSpecies;
                _sinceTarget = 0;
            }
            else
            {
                do species = _rng.Next(_speciesCount); while (species == TargetSpecies);
                _sinceTarget++;
            }

            var sp = new PipeSpawn
            {
                Id = _nextId++,
                Species = species,
                Arc = arc,
                Angle = (float)(_rng.NextDouble() * Math.PI * 2.0),
                Radius = Lerp(_s.RingMin, _s.RingMax, (float)_rng.NextDouble()),
                Scale = 2.3f + 1.5f * (float)_rng.NextDouble(),
                Drift = (_rng.NextDouble() < 0.5 ? -1f : 1f) * (0.6f + 1.6f * (float)_rng.NextDouble()),
            };
            _active.Add(sp);
            Spawned?.Invoke(sp);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
