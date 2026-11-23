using System.Collections.Generic;
using Game.Core.Sky;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Unity
{
    /// <summary>
    /// Star-field renderer for <see cref="LevelMode.Stars"/>: a dense stream of background stars flows
    /// toward the camera; each Core entity is a star group. Plain groups are small random clusters,
    /// pattern/decoy groups are constellations whose stars drift from scattered to their true places
    /// as coherence rises. On a find the constellation lines draw themselves, then the group fades.
    /// Occasional shooting stars cross the view. Everything shares one additive star material.
    /// </summary>
    public sealed class StarFieldRenderer : MonoBehaviour, ICloudRenderer
    {
        [SerializeField] Material _starMaterial;
        [SerializeField] Material _lineMaterial;
        [SerializeField] ConstellationCatalog _catalog;
        [SerializeField, Min(1f)] float _groupWidth = 14f;
        [SerializeField, Min(0.05f)] float _starSize = 0.9f;
        [SerializeField, Range(0.3f, 1f)] float _pickRadius = 0.7f;
        [SerializeField, Min(0.1f)] float _foundDuration = 2.4f;
        [SerializeField, Min(1f)] float _shootingStarInterval = 9f;

        sealed class GroupStar
        {
            public Vector2 True;
            public Vector2 Scatter;
            public float Brightness;
            public Color Color;
            public float Phase;
        }

        sealed class View
        {
            public CloudInstance Cloud;
            public readonly List<GroupStar> Stars = new List<GroupStar>(16);
            public ConstellationCatalog.Entry Entry;
            public float Width;
            public float Fade;
            public float FoundAt = -1f;
            public float WrongAt = -1f;
            public Vector3 Center;
            public float Coherence;
            public LineRenderer Lines;
        }

        static readonly Color[] Temperatures =
        {
            new Color(0.62f, 0.72f, 1f),   // blue-white
            new Color(0.85f, 0.9f, 1f),    // white-blue
            new Color(1f, 0.98f, 0.92f),   // white
            new Color(1f, 0.9f, 0.7f),     // yellow
            new Color(1f, 0.72f, 0.5f),    // orange
        };

        readonly Dictionary<int, View> _views = new Dictionary<int, View>();
        readonly Stack<LineRenderer> _linePool = new Stack<LineRenderer>();
        readonly List<ParticleSystem.Particle> _groupBuf = new List<ParticleSystem.Particle>(512);
        CloudRenderContext _ctx;
        ParticleSystem _stream;
        ParticleSystem _groups;
        ParticleSystem _shooting;
        ParticleSystem.Particle[] _groupArray = new ParticleSystem.Particle[512];
        float _nextShooting;
        float _blend;
        float _flightSpeed = 5f;

        /// <summary>0 = pattern stars clearly brighter and tidy, 1 = pattern buried in the field.</summary>
        public float ShapeBlend
        {
            get => _blend;
            set => _blend = Mathf.Clamp01(value);
        }

        public void Begin(CloudRenderContext context)
        {
            Clear();
            _ctx = context;
            if (_groups == null) BuildSystems();
            var theme = context.Theme;
            ConfigureStream(theme, context.FarDepth, context.NearDepth);
            _nextShooting = Time.time + _shootingStarInterval * 0.5f;
        }

        /// <summary>The flight speed is a level value; the stream must match it.</summary>
        public void SetFlightSpeed(float speed) => _flightSpeed = Mathf.Max(0.1f, speed);

        public void Spawn(CloudInstance cloud)
        {
            if (_ctx == null || _views.ContainsKey(cloud.Id)) return;
            var rng = new System.Random(cloud.Seed);
            float R() => (float)rng.NextDouble();

            var v = new View { Cloud = cloud, Width = _groupWidth * cloud.Scale };
            v.Entry = cloud.HasShape && _catalog != null ? _catalog.Find(cloud.ShapeId) : null;
            if (v.Entry != null)
            {
                foreach (var s in v.Entry.stars)
                    v.Stars.Add(new GroupStar
                    {
                        True = s.position,
                        Scatter = new Vector2(R() - 0.5f, R() - 0.5f) * 0.7f,
                        Brightness = s.brightness,
                        Color = Temperatures[rng.Next(Temperatures.Length)],
                        Phase = R() * 6.28f,
                    });
                // Loose extra stars that fade out as the pattern comes together (more when blended).
                var extras = 2 + rng.Next(3);
                for (var i = 0; i < extras; i++)
                    v.Stars.Add(new GroupStar
                    {
                        True = new Vector2(R() - 0.5f, R() - 0.5f) * 0.9f,
                        Scatter = Vector2.zero,
                        Brightness = -(0.3f + 0.3f * R()),   // negative = extra
                        Color = Temperatures[rng.Next(Temperatures.Length)],
                        Phase = R() * 6.28f,
                    });
            }
            else
            {
                var count = 4 + rng.Next(6);
                for (var i = 0; i < count; i++)
                    v.Stars.Add(new GroupStar
                    {
                        True = new Vector2(R() - 0.5f, R() - 0.5f) * 0.8f,
                        Scatter = Vector2.zero,
                        Brightness = 0.25f + 0.55f * R() * R(),
                        Color = Temperatures[rng.Next(Temperatures.Length)],
                        Phase = R() * 6.28f,
                    });
            }
            _views[cloud.Id] = v;
            Sync(cloud, 0f);
        }

        public void Sync(CloudInstance cloud, float coherence)
        {
            if (!_views.TryGetValue(cloud.Id, out var v)) return;
            var t = Time.time;
            var wrong = v.WrongAt >= 0f ? 1f - Mathf.Clamp01((t - v.WrongAt) / 0.45f) : 0f;
            var shake = wrong > 0f ? Mathf.Sin(t * 55f) * wrong * v.Width * 0.02f : 0f;
            v.Center = new Vector3(cloud.X + shake, cloud.Y, cloud.Depth);

            var far = _ctx.FarDepth;
            var fadeIn = Mathf.Clamp01((far - cloud.Depth) / (far * 0.3f));
            var fadeOut = Mathf.Clamp01((cloud.Depth - _ctx.NearDepth - 2f) / 10f);
            v.Fade = fadeIn * fadeOut;
            v.Coherence = coherence;
            v.Cloud = cloud;   // stars are emitted as particles in LateUpdate from the view state
        }

        void LateUpdate()
        {
            if (_ctx == null || _groups == null) return;
            var cam = _ctx.Camera;
            var t = Time.time;
            _groupBuf.Clear();

            foreach (var v in _views.Values)
            {
                var cloud = v.Cloud;
                var coh = v.Entry != null ? Mathf.Clamp01(v.Coherence) : 0f;
                var found = v.FoundAt >= 0f ? Mathf.Clamp01((t - v.FoundAt) / _foundDuration) : 0f;
                if (v.FoundAt >= 0f) coh = 1f;
                var gather = Mathf.SmoothStep(0f, 1f, coh);
                var fade = v.Fade * (1f - Mathf.SmoothStep(0f, 1f, (found - 0.55f) / 0.45f));
                if (fade <= 0.002f) continue;

                // Blend: pattern stars lose their brightness edge over the field and stay looser.
                var patternGain = Mathf.Lerp(1.9f, 1.1f, _blend);
                var looseness = Mathf.Lerp(1f, 1.5f, _blend);

                foreach (var s in v.Stars)
                {
                    var extra = s.Brightness < 0f;
                    var b = Mathf.Abs(s.Brightness);
                    Vector2 local;
                    float bright;
                    if (v.Entry == null)
                    {
                        local = s.True;
                        bright = b;
                    }
                    else if (extra)
                    {
                        // Extras fade as the pattern gathers; with blend they linger longer.
                        var keep = 1f - Mathf.SmoothStep(0f, 1f, (gather - 0.3f * _blend) / (0.8f - 0.3f * _blend));
                        if (keep <= 0.01f) continue;
                        local = s.True;
                        bright = b * keep;
                    }
                    else
                    {
                        local = Vector2.Lerp(s.True + s.Scatter * looseness, s.True, gather);
                        bright = b * Mathf.Lerp(0.55f, 1f, gather) * patternGain;
                        bright *= 1f + 0.35f * Mathf.SmoothStep(0f, 1f, found / 0.3f) * (1f - found);
                    }
                    var pos = v.Center + new Vector3(local.x, local.y, 0f) * v.Width;
                    var twinkle = 0.9f + 0.1f * Mathf.Sin(t * 1.7f + s.Phase);
                    var size = _starSize * (0.5f + 1.3f * bright) * (1f + 0.4f * found);
                    var p = new ParticleSystem.Particle
                    {
                        position = pos,
                        startSize = size,
                        startColor = s.Color * new Color(1f, 1f, 1f, Mathf.Clamp01(bright * fade * twinkle)),
                        remainingLifetime = 1000f,
                        startLifetime = 1000f,
                    };
                    _groupBuf.Add(p);
                }

                UpdateLines(v, found, fade);
            }

            if (_groupArray.Length < _groupBuf.Count) _groupArray = new ParticleSystem.Particle[_groupBuf.Count * 2];
            _groupBuf.CopyTo(_groupArray);
            _groups.SetParticles(_groupArray, _groupBuf.Count);

            if (t >= _nextShooting)
            {
                FireShootingStar(cam);
                _nextShooting = t + _shootingStarInterval * (0.6f + Random.value * 0.8f);
            }
        }

        void UpdateLines(View v, float found, float fade)
        {
            if (v.Entry == null || v.FoundAt < 0f)
            {
                if (v.Lines != null) ReleaseLines(v);
                return;
            }
            if (v.Lines == null) v.Lines = _linePool.Count > 0 ? _linePool.Pop() : NewLines();
            v.Lines.gameObject.SetActive(true);

            var lines = v.Entry.lines;
            var segs = lines.Count / 2;
            var draw = Mathf.Clamp01(found / 0.5f) * segs;   // segments draw in one by one
            var pts = new List<Vector3>(segs * 2);
            for (var i = 0; i < segs; i++)
            {
                var a = v.Entry.stars[lines[i * 2]].position;
                var b = v.Entry.stars[lines[i * 2 + 1]].position;
                var k = Mathf.Clamp01(draw - i);
                if (k <= 0f) break;
                var pa = v.Center + new Vector3(a.x, a.y, 0f) * v.Width;
                var pb = v.Center + new Vector3(Mathf.Lerp(a.x, b.x, k), Mathf.Lerp(a.y, b.y, k), 0f) * v.Width;
                pts.Add(pa);
                pts.Add(pb);
            }
            // LineRenderer draws a strip; emit each segment as its own 2-point renderer would be
            // heavier, so build a strip that revisits points (tiny overdraw, invisible additively).
            v.Lines.positionCount = pts.Count;
            if (pts.Count > 0) v.Lines.SetPositions(pts.ToArray());
            var c = new Color(0.7f, 0.85f, 1f, 0.9f * fade);
            v.Lines.startColor = c;
            v.Lines.endColor = c;
            v.Lines.widthMultiplier = v.Width * 0.009f;
        }

        public void MarkFound(int cloudId)
        {
            if (_views.TryGetValue(cloudId, out var v) && v.FoundAt < 0f) v.FoundAt = Time.time;
        }

        public void MarkWrong(int cloudId)
        {
            if (_views.TryGetValue(cloudId, out var v)) v.WrongAt = Time.time;
        }

        public void Despawn(int cloudId)
        {
            if (!_views.TryGetValue(cloudId, out var v)) return;
            if (v.Lines != null) ReleaseLines(v);
            _views.Remove(cloudId);
        }

        public bool TryPick(Vector2 screenPosition, out int cloudId)
        {
            cloudId = 0;
            var cam = _ctx?.Camera;
            if (cam == null) return false;
            var pxPerUnitAt1 = cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            View bestShaped = null, bestPlain = null;
            var bestShapedScore = float.MaxValue;
            var bestPlainDepth = float.MaxValue;
            foreach (var v in _views.Values)
            {
                if (v.FoundAt >= 0f || v.Fade < 0.2f) continue;
                var sp = cam.WorldToScreenPoint(v.Center);
                if (sp.z <= 0.1f) continue;
                var radiusPx = v.Width * 0.5f * _pickRadius * pxPerUnitAt1 / sp.z;
                var d = Vector2.Distance(screenPosition, sp) / radiusPx;
                if (d > 1f) continue;
                if (v.Entry != null)
                {
                    if (d < bestShapedScore) { bestShapedScore = d; bestShaped = v; }
                }
                else if (sp.z < bestPlainDepth) { bestPlainDepth = sp.z; bestPlain = v; }
            }
            var hit = bestShaped ?? bestPlain;
            if (hit == null) return false;
            cloudId = hit.Cloud.Id;
            return true;
        }

        public bool TryGetCenter(int cloudId, out Vector3 world)
        {
            world = default;
            if (!_views.TryGetValue(cloudId, out var v)) return false;
            world = v.Center;
            return true;
        }

        public void Clear()
        {
            var ids = new List<int>(_views.Keys);
            foreach (var id in ids) Despawn(id);
            if (_groups != null) _groups.Clear();
        }

        // ---- systems ----------------------------------------------------------------------------

        void BuildSystems()
        {
            _stream = NewSystem("Stream");
            _groups = NewSystem("Groups");
            _shooting = NewSystem("ShootingStars");
            var trails = _shooting.trails;
            trails.enabled = true;
            trails.lifetime = 0.35f;
            trails.widthOverTrail = 0.6f;
            trails.inheritParticleColor = true;
            trails.dieWithParticles = true;
            var tr = _shooting.GetComponent<ParticleSystemRenderer>();
            tr.trailMaterial = _starMaterial;
            tr.renderMode = ParticleSystemRenderMode.Billboard;
        }

        ParticleSystem NewSystem(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startSpeed = 0f;
            main.startLifetime = 1000f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _starMaterial;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.None;
            r.maxParticleSize = 0.5f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.SizeX,
                ParticleSystemVertexStream.Center,
            });
            ps.Play();
            return ps;
        }

        void ConfigureStream(SkyThemeAsset theme, float far, float near)
        {
            var count = theme != null ? theme.streamStarCount : 1600;
            var span = Mathf.Max(1f, far - near);
            var life = span / _flightSpeed;
            _stream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _stream.main;
            main.startLifetime = life;
            main.maxParticles = count + 50;
            main.prewarm = true;
            // Power-law sizes: most stars tiny, a few bright.
            var sizeCurve = new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(0.7f, 0.2f), new Keyframe(0.95f, 0.6f), new Keyframe(1f, 1.4f));
            main.startSize = new ParticleSystem.MinMaxCurve(_starSize * (theme != null ? theme.streamStarSize : 1f), sizeCurve);
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Temperatures[0], 0f), new GradientColorKey(Temperatures[1], 0.3f),
                    new GradientColorKey(Temperatures[2], 0.6f), new GradientColorKey(Temperatures[3], 0.85f),
                    new GradientColorKey(Temperatures[4], 1f),
                },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };

            var shape = _stream.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 0f, far);
            shape.scale = new Vector3(60f, 90f, span * 0.05f);

            var vel = _stream.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            vel.z = new ParticleSystem.MinMaxCurve(-_flightSpeed * 1.01f, -_flightSpeed * 0.99f);

            var col = _stream.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.9f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;

            var em = _stream.emission;
            em.enabled = true;
            em.rateOverTime = count / life;
            _stream.Play();
        }

        void FireShootingStar(Camera cam)
        {
            if (cam == null) return;
            var depth = 30f + Random.value * 40f;
            var half = depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var start = new Vector3((Random.value - 0.5f) * half * 1.2f, half * (0.6f + Random.value * 0.5f), depth);
            var dir = new Vector3((Random.value - 0.5f) * 1.2f, -1f, 0f).normalized;
            var p = new ParticleSystem.EmitParams
            {
                position = start,
                velocity = dir * (half * 1.4f),
                startLifetime = 0.9f,
                startSize = _starSize * 0.8f,
                startColor = new Color(1f, 0.97f, 0.9f, 1f),
            };
            _shooting.Emit(p, 1);
        }

        LineRenderer NewLines()
        {
            var go = new GameObject("ConstellationLines", typeof(LineRenderer));
            go.transform.SetParent(transform, false);
            var lr = go.GetComponent<LineRenderer>();
            lr.sharedMaterial = _lineMaterial != null ? _lineMaterial : _starMaterial;
            lr.useWorldSpace = true;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        void ReleaseLines(View v)
        {
            v.Lines.positionCount = 0;
            v.Lines.gameObject.SetActive(false);
            _linePool.Push(v.Lines);
            v.Lines = null;
        }
    }
}
