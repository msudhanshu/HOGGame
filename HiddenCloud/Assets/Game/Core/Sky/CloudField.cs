using System;
using System.Collections.Generic;
using Nixin.Game.Core;

namespace Game.Core.Sky
{
    /// <summary>
    /// The endless stream of clouds flowing toward the camera. Spawns plain clouds steadily and
    /// pattern / decoy clouds on the level's schedule. A pattern that flies past unfound goes back
    /// in the queue, so there is no fail state.
    /// </summary>
    public sealed class CloudField
    {
        readonly SkyLevelDef _def;
        readonly IRandomSource _rng;
        readonly List<CloudInstance> _clouds = new List<CloudInstance>();
        readonly List<string> _pendingShapes = new List<string>();
        readonly List<CloudInstance> _scratch = new List<CloudInstance>();
        int _nextId = 1;
        float _plainTimer;
        float _patternTimer;
        float _sinceShaped = 1e9f;

        public event Action<CloudInstance> Spawned;
        public event Action<CloudInstance> Removed;
        /// <summary>A pattern cloud left the screen without being found; its shape was re-queued.</summary>
        public event Action<CloudInstance> PatternMissed;

        public CloudField(SkyLevelDef def, IRandomSource rng)
        {
            _def = def ?? throw new ArgumentNullException(nameof(def));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            foreach (var t in def.Targets)
                for (var i = 0; i < t.Count; i++)
                    _pendingShapes.Add(t.ShapeId);
            Shuffle(_pendingShapes);
            // First pattern comes a little sooner than the steady interval.
            _patternTimer = def.PatternInterval * 0.5f;
        }

        public SkyLevelDef Def => _def;
        public IReadOnlyList<CloudInstance> Clouds => _clouds;
        public IReadOnlyList<string> PendingShapes => _pendingShapes;

        /// <summary>Stop spawning new pattern clouds (e.g. once the level is complete).</summary>
        public bool PatternsEnabled { get; set; } = true;

        /// <summary>Fills the depth range with plain clouds so the sky is not empty on the first frame.</summary>
        public void Prewarm()
        {
            var span = _def.FarDepth - _def.NearDepth;
            var count = (int)(span / (_def.FlightSpeed * _def.PlainInterval));
            for (var i = 0; i < count && _clouds.Count < _def.MaxClouds; i++)
            {
                var depth = _def.NearDepth + span * (float)_rng.NextDouble();
                SpawnPlain(depth);
            }
        }

        public CloudInstance Find(int id)
        {
            foreach (var c in _clouds)
                if (c.Id == id) return c;
            return null;
        }

        /// <summary>0 at the far plane, 1 at the near plane.</summary>
        public float Progress(float depth)
        {
            var span = _def.FarDepth - _def.NearDepth;
            var t = (_def.FarDepth - depth) / span;
            return t < 0f ? 0f : t > 1f ? 1f : t;
        }

        /// <summary>How strongly a shaped cloud holds its shape at this depth (0 loose, 1 exact).</summary>
        public float Coherence(float depth)
        {
            var t = (float)Math.Pow(Progress(depth), _def.ClarityExponent);
            return _def.CoherenceAtFar + (_def.CoherenceAtNear - _def.CoherenceAtFar) * t;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            var step = _def.FlightSpeed * dt;
            _scratch.Clear();
            foreach (var c in _clouds)
            {
                c.Depth -= step;
                if (c.Depth < _def.NearDepth) _scratch.Add(c);
            }

            foreach (var c in _scratch)
            {
                _clouds.Remove(c);
                if (c.Kind == CloudKind.Pattern && c.State == CloudState.Approaching)
                {
                    c.State = CloudState.Passed;
                    _pendingShapes.Add(c.ShapeId);
                    PatternMissed?.Invoke(c);
                }
                Removed?.Invoke(c);
            }

            // Keep clear sky around each pattern: no plain spawns shortly before or after one.
            var clearance = _def.PatternClearance;
            var nearPattern = PatternsEnabled && (_patternTimer <= clearance || _sinceShaped < clearance);
            _sinceShaped += dt;

            _plainTimer -= dt;
            while (_plainTimer <= 0f)
            {
                _plainTimer += _def.PlainInterval;
                if (!nearPattern && _clouds.Count < _def.MaxClouds) SpawnPlain(_def.FarDepth);
            }

            _patternTimer -= dt;
            if (_patternTimer <= 0f)
            {
                _patternTimer = _def.PatternInterval;
                if (TrySpawnShaped()) _sinceShaped = 0f;
            }
        }

        bool TrySpawnShaped()
        {
            if (!PatternsEnabled) return false;
            if (ActiveShaped() >= _def.MaxActivePatterns) return false;

            var decoy = _def.DecoyChance > 0f && _def.DecoyShapes.Count > 0 && _rng.NextDouble() < _def.DecoyChance;
            if (decoy)
            {
                var shape = _def.DecoyShapes[_rng.NextInt(_def.DecoyShapes.Count)];
                Spawn(CloudKind.Decoy, shape, _def.FarDepth, 0.35f, 1.3f);
                return true;
            }

            if (_pendingShapes.Count == 0) return false;
            var next = _pendingShapes[0];
            _pendingShapes.RemoveAt(0);
            Spawn(CloudKind.Pattern, next, _def.FarDepth, 0.35f, 1.3f);
            return true;
        }

        int ActiveShaped()
        {
            var n = 0;
            foreach (var c in _clouds)
                if (c.HasShape && c.State == CloudState.Approaching) n++;
            return n;
        }

        void SpawnPlain(float depth) => Spawn(CloudKind.Plain, null, depth, 1f, 0.8f + 0.6f * (float)_rng.NextDouble());

        CloudInstance Spawn(CloudKind kind, string shape, float depth, float spreadFactor, float scale)
        {
            var c = new CloudInstance
            {
                Id = _nextId++,
                Kind = kind,
                ShapeId = shape,
                X = Range(_def.SpreadX * spreadFactor),
                Y = Range(_def.SpreadY * spreadFactor),
                Depth = depth,
                Scale = scale,
                Seed = _rng.NextInt(int.MaxValue),
                State = CloudState.Approaching,
            };
            _clouds.Add(c);
            Spawned?.Invoke(c);
            return c;
        }

        float Range(float half) => ((float)_rng.NextDouble() * 2f - 1f) * half;

        void Shuffle(List<string> list)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = _rng.NextInt(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
