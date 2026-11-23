using System.Collections.Generic;
using Game.Core.Circuit;
using UnityEngine;

namespace Game.Unity.Circuit
{
    /// <summary>
    /// Power-on overlay: current creeps out from the + terminal along live copper (so it visibly stops at a
    /// break), loads glow when lit and flicker when dim, a short flashes the burnt cap. Also hosts the small
    /// spark bursts used by solder / flip / swap repairs. Lives under the board root (board units).
    /// </summary>
    public sealed class CircuitPowerFx : MonoBehaviour
    {
        const float NodesPerSecond = 55f;
        const float HoldSeconds = 2.4f;
        const float FadeSeconds = 0.6f;
        const float DimTag = 100000f;

        CircuitBoardDef _board;
        CircuitPalette _pal;
        Mesh _glowMesh;
        Mesh _sparkMesh;
        readonly CircuitMesh _m = new CircuitMesh();
        readonly CircuitMesh _s = new CircuitMesh();
        readonly List<Color32> _base = new List<Color32>();
        readonly List<float> _tags = new List<float>();
        Color32[] _colors;
        float _start = -1f;
        float _maxDepth;

        struct Spark
        {
            public Vector2 Pos;
            public Vector2 Vel;
            public float Life;
            public float Age;
            public Color32 Color;
            public float Size;
        }

        readonly List<Spark> _sparks = new List<Spark>(128);

        public bool Playing => _start >= 0f && Time.time - _start < Duration;
        public float Duration => _maxDepth / NodesPerSecond + HoldSeconds + FadeSeconds;
        /// <summary>Seconds until the current front reaches the furthest powered node.</summary>
        public float TravelSeconds => _maxDepth / NodesPerSecond;

        public static CircuitPowerFx Create(CircuitBoardRenderer board, Material material)
        {
            var go = new GameObject("CircuitPowerFx");
            go.layer = board.gameObject.layer;
            go.transform.SetParent(board.transform, false);
            var fx = go.AddComponent<CircuitPowerFx>();
            fx._board = board.Board;
            fx._pal = board.Palette;
            fx._glowMesh = fx.MakeChild("Glow", material, 10);
            fx._sparkMesh = fx.MakeChild("Sparks", material, 20);
            return fx;
        }

        Mesh MakeChild(string name, Material material, int order)
        {
            var go = new GameObject(name);
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mf.sharedMesh = mesh;
            return mesh;
        }

        void OnDestroy()
        {
            CircuitMesh.Release(_glowMesh);
            CircuitMesh.Release(_sparkMesh);
        }

        public void Stop()
        {
            _start = -1f;
            _glowMesh.Clear();
        }

        public void Play(CircuitSolveResult result, ICollection<int> activeFaults)
        {
            _m.Clear();
            _maxDepth = 0f;
            var gapped = new HashSet<long>();
            foreach (var f in _board.Faults)
                if (f.Kind == CircuitFaultKind.TraceGap && activeFaults.Contains(f.Id))
                    gapped.Add(((long)f.TraceIndex << 32) | (uint)f.Step);

            Color32 cur = _pal.current;
            if (!result.Shorted)
            {
                for (var ti = 0; ti < _board.Traces.Count; ti++)
                {
                    var t = _board.Traces[ti];
                    for (var s = 0; s + 1 < t.Path.Count; s++)
                    {
                        if (gapped.Contains(((long)ti << 32) | (uint)s))
                            continue;
                        var a = t.Path[s];
                        var b = t.Path[s + 1];
                        var da = result.Depth[_board.NodeId(a)];
                        var db = result.Depth[_board.NodeId(b)];
                        if (da < 0 || db < 0)
                            continue;
                        _m.SetTag(Mathf.Min(da, db));
                        _maxDepth = Mathf.Max(_maxDepth, Mathf.Max(da, db));
                        _m.Line(a.X, a.Y, b.X, b.Y, t.Width * 0.55f, cur);
                        _m.Disc(a.X, a.Y, t.Width * 0.275f, cur);
                    }
                }

                foreach (var kv in result.Loads)
                {
                    if (kv.Value == LoadState.Off)
                        continue;
                    var part = _board.Parts[kv.Key];
                    var depth = Mathf.Max(result.Depth[_board.NodeId(part.Pads[0].At)], result.Depth[_board.NodeId(part.Pads[1].At)]);
                    _m.SetTag(kv.Value == LoadState.Dim ? DimTag + depth : depth);
                    var cx = part.Body.CenterX;
                    var cy = part.Body.CenterY;
                    var bulb = part.Kind == CircuitPartKind.Bulb;
                    var color = bulb ? _pal.lit : (Color)Color.Lerp(_pal.Led(part.Led), Color.white, 0.25f);
                    var clear = new Color(color.r, color.g, color.b, 0f);
                    _m.Disc(cx, cy, bulb ? 6.5f : 3.6f, new Color(color.r, color.g, color.b, 0.55f), clear);
                    _m.Disc(cx, cy, bulb ? 2.0f : 1.05f, new Color(1f, 1f, 0.92f, 0.95f), new Color(color.r, color.g, color.b, 0.85f));
                }
            }
            else
            {
                Color32 hot = _pal.shortFlash;
                var clear = new Color32(hot.r, hot.g, hot.b, 0);
                foreach (var id in result.ShortingParts)
                {
                    var part = _board.Parts[id];
                    _m.SetTag(0f);
                    _m.Disc(part.Body.CenterX, part.Body.CenterY, 4.5f, hot, clear);
                    Burst(new Vector2(part.Body.CenterX, part.Body.CenterY), _pal.shortFlash, 40, 7f);
                }
            }

            _m.ToMesh(_glowMesh);
            _base.Clear();
            foreach (var c in _m.Colors)
                _base.Add(CircuitMesh.LinearSpace ? CircuitMesh.ToLinear(c) : c);
            _tags.Clear();
            _tags.AddRange(_m.Tags);
            _colors = new Color32[_base.Count];
            _start = Time.time;
            Animate();
        }

        /// <summary>Small spark spray at a board point (solder, flip, swap).</summary>
        public void Burst(Vector2 boardPos, Color color, int count = 18, float speed = 4f)
        {
            for (var i = 0; i < count; i++)
            {
                var a = Random.value * Mathf.PI * 2f;
                var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed * Random.Range(0.35f, 1f);
                _sparks.Add(new Spark
                {
                    Pos = boardPos,
                    Vel = v,
                    Life = Random.Range(0.25f, 0.6f),
                    Color = Color.Lerp(color, Color.white, Random.value * 0.5f),
                    Size = Random.Range(0.06f, 0.14f)
                });
            }
        }

        void Update()
        {
            Animate();
            TickSparks();
        }

        void Animate()
        {
            if (_start < 0f || _colors == null)
                return;
            var t = Time.time - _start;
            if (t > Duration)
            {
                Stop();
                return;
            }

            var front = t * NodesPerSecond;
            var fade = t > Duration - FadeSeconds ? Mathf.Clamp01((Duration - t) / FadeSeconds) : 1f;
            var pulse = 0.82f + 0.18f * Mathf.Sin(t * 9f);
            for (var i = 0; i < _colors.Length; i++)
            {
                var tag = _tags[i];
                var dim = tag >= DimTag;
                if (dim)
                    tag -= DimTag;
                var on = Mathf.Clamp01((front - tag) / 3f);
                var k = on * fade * pulse;
                if (dim)
                    k *= Mathf.PerlinNoise(t * 14f, i * 0.01f) > 0.55f ? 0.65f : 0.08f;
                var c = _base[i];
                _colors[i] = new Color32(c.r, c.g, c.b, (byte)(c.a * k));
            }

            _glowMesh.colors32 = _colors;
        }

        void TickSparks()
        {
            if (_sparks.Count == 0)
            {
                if (_sparkMesh.vertexCount > 0)
                    _sparkMesh.Clear();
                return;
            }

            _s.Clear();
            var dt = Time.deltaTime;
            for (var i = _sparks.Count - 1; i >= 0; i--)
            {
                var sp = _sparks[i];
                sp.Age += dt;
                if (sp.Age >= sp.Life)
                {
                    _sparks.RemoveAt(i);
                    continue;
                }

                sp.Pos += sp.Vel * dt;
                sp.Vel *= 1f - 3f * dt;
                _sparks[i] = sp;
                var k = 1f - sp.Age / sp.Life;
                var c = sp.Color;
                c.a = (byte)(255 * k);
                var tail = sp.Pos - sp.Vel.normalized * Mathf.Min(0.5f, sp.Vel.magnitude * 0.05f);
                _s.Line(tail.x, tail.y, sp.Pos.x, sp.Pos.y, sp.Size, c);
            }

            _s.ToMesh(_sparkMesh);
        }
    }
}
