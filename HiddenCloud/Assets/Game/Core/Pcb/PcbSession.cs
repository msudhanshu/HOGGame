using System;
using System.Collections.Generic;

namespace Game.Core.Pcb
{
    /// <summary>Component families that can sit on the board (decor and tap targets).</summary>
    public enum PcbPartKind
    {
        Resistor, Capacitor, Led, Chip, Fuse, Crystal, Transistor,
    }

    /// <summary>The four faces of the square corridor the camera flies down.</summary>
    public enum PcbSurface
    {
        Floor = 0, Ceiling = 1, LeftWall = 2, RightWall = 3,
    }

    /// <summary>Tuning for one endless PCB dive. Plain data so themes can serialise it.</summary>
    [Serializable]
    public sealed class PcbSettings
    {
        public float BaseSpeed = 5f;
        public float MaxSpeed = 13f;
        /// <summary>Speed gained per second of play until MaxSpeed.</summary>
        public float RampPerSecond = 0.07f;
        public int Lives = 3;

        /// <summary>Metres ahead of the camera that new targets/decoys appear.</summary>
        public float SpawnAhead = 60f;
        /// <summary>Metres behind the camera before a spawn is dropped.</summary>
        public float DespawnBehind = 4f;
        public float SpacingEasy = 6f;
        public float SpacingHard = 3f;

        public float TargetShareEasy = 0.4f;
        public float TargetShareHard = 0.25f;
        /// <summary>A target is guaranteed at least once per this many spawns.</summary>
        public int MaxSpawnsWithoutTarget = 5;
        public int HitsPerTarget = 4;
        public float MaxSecondsPerTarget = 22f;

        /// <summary>Corridor interior size in metres (camera flies along its centre).</summary>
        public float CorridorWidth = 8f;
        public float CorridorHeight = 6f;

        public int HitScore = 100;
        public int StreakBonus = 10;
        public int MaxStreakBonusSteps = 10;
    }

    /// <summary>One tappable part: lies on a corridor face at a distance along the tunnel.</summary>
    public sealed class PcbSpawn
    {
        public int Id;
        /// <summary>Index into the theme's species list.</summary>
        public int Species;
        /// <summary>Absolute distance along the endless corridor.</summary>
        public float Z;
        public PcbSurface Surface;
        /// <summary>-1..1 across the face.</summary>
        public float Lane;
        public float Scale;
        public float Yaw;
        public bool Resolved;
    }

    public enum PcbTapKind { Empty, Hit, Decoy }

    public struct PcbTapResult
    {
        public PcbTapKind Kind;
        public int Delta;
        public bool LostLife;
        public bool Over;
    }

    /// <summary>
    /// Rules of PCB Dive: the camera glides down a circuit corridor; parts pass by; tap the current target part,
    /// avoid the decoys. Deterministic for a seed. No rendering here.
    /// </summary>
    public sealed class PcbSession
    {
        readonly PcbSettings _s;
        readonly int _speciesCount;
        readonly Random _rng;
        readonly List<PcbSpawn> _active = new List<PcbSpawn>();
        float _nextSpawnZ;
        int _nextId = 1;
        int _sinceTarget;
        int _hitsThisTarget;
        float _targetAge;

        public PcbSession(PcbSettings settings, int speciesCount, int seed)
        {
            _s = settings ?? new PcbSettings();
            _speciesCount = Math.Max(2, speciesCount);
            _rng = new Random(seed);
            Lives = _s.Lives;
            Speed = _s.BaseSpeed;
            TargetSpecies = _rng.Next(_speciesCount);
            _nextSpawnZ = _s.SpawnAhead * 0.6f;
        }

        public event Action<PcbSpawn> Spawned;
        public event Action<PcbSpawn> Removed;
        /// <summary>A target drifted past unclaimed (streak resets; no life lost).</summary>
        public event Action<PcbSpawn> Missed;
        public event Action<int> TargetChanged;
        public event Action Over;

        public PcbSettings Settings => _s;
        public IReadOnlyList<PcbSpawn> Active => _active;
        /// <summary>Distance the camera has flown.</summary>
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

            while (Travelled + _s.SpawnAhead >= _nextSpawnZ)
            {
                Spawn(_nextSpawnZ);
                var spacing = Lerp(_s.SpacingEasy, _s.SpacingHard, Difficulty);
                _nextSpawnZ += spacing * (0.7f + 0.6f * (float)_rng.NextDouble());
            }

            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var sp = _active[i];
                if (sp.Z > Travelled - _s.DespawnBehind) continue;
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

        public PcbTapResult Tap(int spawnId)
        {
            var result = new PcbTapResult { Kind = PcbTapKind.Empty };
            if (IsOver) return result;
            PcbSpawn sp = null;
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
                result.Kind = PcbTapKind.Hit;
                result.Delta = _s.HitScore + bonus;
                Score += result.Delta;
                if (++_hitsThisTarget >= _s.HitsPerTarget) NextTarget();
            }
            else
            {
                Streak = 0;
                Lives--;
                result.Kind = PcbTapKind.Decoy;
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

        void Spawn(float z)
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

            var sp = new PcbSpawn
            {
                Id = _nextId++,
                Species = species,
                Z = z,
                Surface = (PcbSurface)_rng.Next(4),
                Lane = (float)(_rng.NextDouble() * 1.7 - 0.85),
                Scale = 1.1f + 0.6f * (float)_rng.NextDouble(),
                Yaw = (float)(_rng.Next(4) * (Math.PI * 0.5)),
            };
            _active.Add(sp);
            Spawned?.Invoke(sp);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
