using System;
using System.Collections.Generic;
using Game.Core.Pipe;
using Nixin.Trail;
using Nixin.Trail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    public struct PipeRunResult
    {
        public int Score;
        public int Hits;
        public int BestStreak;
        public float Seconds;
        public float Metres;
    }

    /// <summary>
    /// Pipe Dive: endless first-person ride along a closed, translucent pipe. Builds the loop (com.nixin.trail),
    /// the themed world around it, runs <see cref="PipeSession"/>, picks taps and drives its own small HUD.
    /// The SkyDirector hands over to this for <see cref="Game.Core.Sky.LevelMode.Pipe"/> levels.
    /// </summary>
    public sealed class PipeDiveController : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [SerializeField] Material _pipeMaterial;
        [SerializeField] Material _creatureMaterial;
        [SerializeField, Min(0f)] float _endDelay = 1.6f;

        sealed class View
        {
            public PipeSpawn Spawn;
            public Transform T;
            public MeshRenderer R;
            public MaterialPropertyBlock Mpb;
            public float DriftOffset;
            public float BaseScale;
            public float Pop = -1f; // >= 0 while playing the tap animation
            public bool WasHit;
            public int Phase;
        }

        sealed class Float
        {
            public RectTransform Rt;
            public Text Text;
            public float Age;
        }

        public event Action<PipeRunResult> Ended;
        public event Action<PipeTapResult> Tapped;
        public event Action PauseRequested;

        PipeThemeAsset _theme;
        PipeSession _session;
        TrailLoopRide _ride;
        TrailFrame[] _frames;
        float _loopLength;
        GameObject _root;
        Material _pipeMat;
        Material _creatureMat;
        readonly Dictionary<int, View> _views = new Dictionary<int, View>();
        readonly List<View> _dying = new List<View>();
        readonly List<Float> _floats = new List<Float>();
        bool _running;
        bool _paused;
        float _endTimer;
        bool _ended;
        Color _savedBackground;
        CameraClearFlags _savedClear;

        // HUD
        Canvas _canvas;
        Font _font;
        Text _scoreText, _streakText, _targetName, _targetFind;
        Image _targetSwatch, _targetAccent, _damage;
        readonly List<Image> _hearts = new List<Image>();
        RectTransform _targetPanel;
        float _targetPulse;
        float _damagePulse;

        public bool Running => _running;
        public PipeSession Session => _session;
        public bool Paused
        {
            get => _paused;
            set { _paused = value; if (_ride != null) _ride.Paused = value; }
        }

        // ---- lifecycle --------------------------------------------------------------------------

        public void Begin(PipeThemeAsset theme, int seed)
        {
            End();
            if (theme == null || _camera == null || theme.species.Count < 2) return;
            _theme = theme;
            _ended = false;
            _endTimer = 0f;
            _paused = false;

            _savedClear = _camera.clearFlags;
            _savedBackground = _camera.backgroundColor;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = theme.background;

            _root = new GameObject("PipeWorld");
            var s = theme.settings;
            var radius = s.PipeRadius;
            var loop = ClosedLoop.Options.Default;
            loop.Extents = new Vec3(theme.loopExtents.x, theme.loopExtents.y, theme.loopExtents.z);
            loop.Complexity = theme.loopComplexity;
            loop.MinBendRadius = Mathf.Max(4f, radius * 3.4f);
            loop.MinClearance = radius * 2f + 2.5f;
            var pts = ClosedLoop.Generate(seed, loop, out _);
            var v3 = new Vector3[pts.Length];
            for (var i = 0; i < pts.Length; i++) v3[i] = new Vector3(pts[i].X, pts[i].Y, pts[i].Z);
            _frames = TrailLoop.BuildClosed(v3);
            _loopLength = TrailLoop.LoopLength(_frames);

            BuildPipe(radius);
            BuildMaterials();
            BuildProps(seed, radius);

            _session = new PipeSession(s, theme.species.Count, seed);
            _session.Spawned += OnSpawned;
            _session.Removed += OnRemoved;
            _session.TargetChanged += OnTargetChanged;
            _session.Over += OnOver;

            _ride = _root.AddComponent<TrailLoopRide>();
            _ride.Target = _camera;
            _ride.FarClip = Mathf.Max(60f, theme.fadeEnd + 20f);
            _ride.FieldOfView = 74f;
            _ride.LookAhead = 4f;
            _ride.SpeedProvider = () => _session == null ? 0f : _session.IsOver ? 1.5f : _session.Speed;
            _ride.Begin(_frames, 0f);

            BuildHud();
            RefreshHud();
            OnTargetChanged(_session.TargetSpecies);
            _running = true;
        }

        public void End()
        {
            _running = false;
            if (_session != null)
            {
                _session.Spawned -= OnSpawned;
                _session.Removed -= OnRemoved;
                _session.TargetChanged -= OnTargetChanged;
                _session.Over -= OnOver;
                _session = null;
            }
            if (_ride != null) { _ride.End(); Destroy(_ride); _ride = null; }
            if (_camera != null && _theme != null)
            {
                _camera.clearFlags = _savedClear;
                _camera.backgroundColor = _savedBackground;
            }
            _views.Clear();
            _dying.Clear();
            _floats.Clear();
            if (_root != null) Destroy(_root);
            _root = null;
            if (_canvas != null) Destroy(_canvas.gameObject);
            _canvas = null;
            _hearts.Clear();
            if (_pipeMat != null) Destroy(_pipeMat);
            if (_creatureMat != null) Destroy(_creatureMat);
            _theme = null;
        }

        void OnDestroy() => End();

        // ---- world ------------------------------------------------------------------------------

        void BuildPipe(float radius)
        {
            var go = new GameObject("PipeTube", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = TrailLoop.BuildClosedTube(_frames, radius, _theme.pipeSides, 2f);
            _pipeMat = new Material(_pipeMaterial) { name = "PipeGlass (run)" };
            _pipeMat.SetColor("_Tint", _theme.pipeTint);
            _pipeMat.SetColor("_RimColor", _theme.pipeRim);
            _pipeMat.SetColor("_BandColor", _theme.pipeBand);
            _pipeMat.SetFloat("_Alpha", _theme.pipeBaseAlpha);
            _pipeMat.SetFloat("_RimAlpha", _theme.pipeRimAlpha);
            _pipeMat.SetFloat("_BandAlpha", _theme.pipeBandAlpha);
            _pipeMat.SetFloat("_BandFreq", 0.5f);
            _pipeMat.SetFloat("_RimPower", 3.2f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _pipeMat;
            Quiet(mr);
        }

        void BuildMaterials()
        {
            _creatureMat = new Material(_creatureMaterial) { name = "PipeCreature (run)" };
            _creatureMat.SetColor("_FadeColor", _theme.background);
            _creatureMat.SetFloat("_FadeStart", _theme.fadeStart);
            _creatureMat.SetFloat("_FadeEnd", _theme.fadeEnd);
        }

        void BuildProps(int seed, float radius)
        {
            if (_theme.props.Count == 0) return;
            var rng = new System.Random(seed * 31 + 7);
            var step = 10f / Mathf.Max(0.1f, _theme.propDensity);
            for (var arc = 0f; arc < _loopLength; arc += step * (0.6f + 0.8f * (float)rng.NextDouble()))
                PlaceProp(rng, arc, radius, _theme.props[rng.Next(_theme.props.Count)], 1.2f, 10f);

            var bubble = new PipeThemeAsset.Prop { shape = PipeShapeKind.Bubble, body = _theme.background, accent = _theme.pipeRim, sizeRange = new Vector2(0.2f, 0.7f) };
            var bstep = 10f / Mathf.Max(0.1f, _theme.bubbleDensity);
            if (_theme.bubbleDensity > 0f)
                for (var arc = 0f; arc < _loopLength; arc += bstep * (0.5f + (float)rng.NextDouble()))
                    PlaceProp(rng, arc, radius, bubble, 0.6f, 7f);
        }

        void PlaceProp(System.Random rng, float arc, float radius, PipeThemeAsset.Prop prop, float minGap, float maxGap)
        {
            var f = TrailLoop.AtLooped(_frames, arc);
            var ang = (float)(rng.NextDouble() * Math.PI * 2.0);
            var dist = radius + minGap + (float)rng.NextDouble() * maxGap;
            var pos = f.Position + (Mathf.Cos(ang) * f.Normal + Mathf.Sin(ang) * f.Binormal) * dist;
            var size = Mathf.Lerp(prop.sizeRange.x, prop.sizeRange.y, (float)rng.NextDouble());

            // keep out of other stretches of the tunnel
            var clear = radius + size * 0.5f + 0.4f;
            for (var i = 0; i < _frames.Length; i++)
                if ((_frames[i].Position - pos).sqrMagnitude < clear * clear) return;

            var go = new GameObject("Prop_" + prop.shape, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root.transform, false);
            go.transform.position = pos;
            var toCentre = (f.Position - pos).normalized;
            var up = Mathf.Abs(Vector3.Dot(toCentre, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            go.transform.rotation = Quaternion.LookRotation(toCentre, up) * Quaternion.Euler(0f, 0f, (float)(rng.NextDouble() * 24.0 - 12.0));
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<MeshFilter>().sharedMesh = PipeShapes.Get(prop.shape);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _creatureMat;
            Quiet(mr);
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Body", prop.body);
            mpb.SetColor("_Accent", prop.accent);
            mpb.SetFloat("_Phase", (float)(rng.NextDouble() * 6.0));
            mpb.SetVector("_WaveAxis", new Vector4(1f, 0f, 0f, 0f));
            mpb.SetFloat("_WaveAmp", 0.1f);
            mpb.SetFloat("_WaveSpeed", 1.4f);
            mr.SetPropertyBlock(mpb);
        }

        // ---- creatures --------------------------------------------------------------------------

        void OnSpawned(PipeSpawn sp)
        {
            var def = _theme.species[sp.Species];
            var go = new GameObject("Critter_" + def.displayName, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = PipeShapes.Get(def.shape);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _creatureMat;
            Quiet(mr);
            var v = new View { Spawn = sp, T = go.transform, R = mr, Mpb = new MaterialPropertyBlock(), BaseScale = sp.Scale };
            v.Mpb.SetColor("_Body", def.body);
            v.Mpb.SetColor("_Accent", def.accent);
            v.Mpb.SetFloat("_Phase", sp.Id * 1.7f);
            v.Mpb.SetFloat("_WaveAmp", 0.14f);
            v.Mpb.SetFloat("_WaveSpeed", 7f);
            v.Mpb.SetFloat("_Flash", 0f);
            mr.SetPropertyBlock(v.Mpb);
            _views[sp.Id] = v;
            Pose(v, 0f);
        }

        void OnRemoved(PipeSpawn sp)
        {
            if (!_views.TryGetValue(sp.Id, out var v)) return;
            _views.Remove(sp.Id);
            if (v.Pop >= 0f) return; // the pop animation owns it now
            Destroy(v.T.gameObject);
        }

        void Pose(View v, float time)
        {
            var sp = v.Spawn;
            var f = TrailLoop.AtLooped(_frames, sp.Arc + v.DriftOffset);
            var radial = Mathf.Cos(sp.Angle) * f.Normal + Mathf.Sin(sp.Angle) * f.Binormal;
            var bob = Mathf.Sin(time * 1.3f + sp.Id) * 0.25f;
            v.T.position = f.Position + radial * (sp.Radius + bob);
            var x = f.Tangent * (sp.Drift >= 0f ? 1f : -1f);
            var z = -radial;
            var y = Vector3.Cross(z, x);
            v.T.rotation = Quaternion.LookRotation(z, y);
            if (v.Pop < 0f) v.T.localScale = Vector3.one * v.BaseScale;
        }

        void UpdateViews(float dt)
        {
            var time = Time.time;
            foreach (var kv in _views)
            {
                var v = kv.Value;
                if (v.Pop >= 0f) continue;
                v.DriftOffset += v.Spawn.Drift * dt;
                Pose(v, time);
            }

            for (var i = _dying.Count - 1; i >= 0; i--)
            {
                var v = _dying[i];
                v.Pop += dt / 0.5f;
                var t = Mathf.Clamp01(v.Pop);
                float k;
                if (v.WasHit) k = t < 0.3f ? Mathf.Lerp(1f, 1.5f, t / 0.3f) : Mathf.Lerp(1.5f, 0f, (t - 0.3f) / 0.7f);
                else k = 1f - t * t;
                v.T.localScale = Vector3.one * (v.BaseScale * k);
                if (!v.WasHit) v.T.Rotate(0f, 0f, 540f * dt, Space.Self);
                if (t >= 1f)
                {
                    if (v.T != null) Destroy(v.T.gameObject);
                    _dying.RemoveAt(i);
                }
            }
        }

        // ---- input ------------------------------------------------------------------------------

        void Update()
        {
            if (!_running) return;
            var dt = Time.deltaTime;
            if (!_paused)
            {
                _session.Tick(dt);
                UpdateViews(dt);
                if (!_session.IsOver && SkyTapInput.TryGetTap(out var pos)) HandleTap(pos);
            }
            else UpdateViews(0f);

            if (_session.IsOver && !_ended)
            {
                _endTimer += dt;
                if (_endTimer >= _endDelay)
                {
                    _ended = true;
                    Ended?.Invoke(new PipeRunResult
                    {
                        Score = _session.Score,
                        Hits = _session.Hits,
                        BestStreak = _session.BestStreak,
                        Seconds = _session.Elapsed,
                        Metres = _session.Travelled,
                    });
                }
            }

            AnimateHud(dt);
        }

        void HandleTap(Vector2 screen)
        {
            var id = Pick(screen);
            var r = _session.Tap(id);
            if (r.Kind == PipeTapKind.Empty) return;
            if (_views.TryGetValue(id, out var v))
            {
                _views.Remove(id);
                v.Pop = 0f;
                v.WasHit = r.Kind == PipeTapKind.Hit;
                v.Mpb.SetFloat("_Flash", 0.85f);
                v.Mpb.SetColor("_FlashColor", v.WasHit ? new Color(0.7f, 1f, 0.7f) : new Color(1f, 0.3f, 0.3f));
                v.R.SetPropertyBlock(v.Mpb);
                _dying.Add(v);
            }
            if (r.Kind == PipeTapKind.Hit) SpawnFloat(screen, "+" + r.Delta, new Color(0.7f, 1f, 0.75f));
            else { SpawnFloat(screen, "nope", new Color(1f, 0.45f, 0.4f)); _damagePulse = 1f; }
            RefreshHud();
            Tapped?.Invoke(r);
        }

        int Pick(Vector2 screen)
        {
            var best = 0;
            var bestScore = float.MaxValue;
            var tan = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (var kv in _views)
            {
                var v = kv.Value;
                var sp = _camera.WorldToScreenPoint(v.T.position);
                if (sp.z < 0.4f || sp.z > _theme.fadeEnd) continue;
                var pxPerMetre = Screen.height / (2f * tan * sp.z);
                var r = Mathf.Max(Screen.height * 0.055f, v.BaseScale * 0.5f * pxPerMetre * 1.2f);
                var d = Vector2.Distance(screen, new Vector2(sp.x, sp.y)) / r;
                if (d > 1f) continue;
                var score = d + sp.z * 0.002f;
                if (score < bestScore) { bestScore = score; best = kv.Key; }
            }
            return best;
        }

        void OnTargetChanged(int species)
        {
            if (_targetName == null) return;
            var def = _theme.species[species];
            _targetName.text = def.displayName.ToUpperInvariant();
            _targetSwatch.color = def.body;
            _targetAccent.color = def.accent;
            _targetPulse = 1f;
        }

        void OnOver() { RefreshHud(); _damagePulse = 1f; }

        // ---- HUD --------------------------------------------------------------------------------

        void BuildHud()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("PipeHud", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 20;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var sf = Mathf.Sqrt((Screen.width / 1080f) * (Screen.height / 1920f));
            var inset = Mathf.Max(0f, Screen.height - Screen.safeArea.yMax) / Mathf.Max(0.01f, sf);
            var top = -(40f + inset);

            _damage = Img(go.transform, "Damage", new Color(1f, 0.1f, 0.1f, 0f));
            Stretch(_damage.rectTransform);

            _scoreText = Lbl(go.transform, "Score", "0", 84, FontStyle.Bold, Color.white);
            Anchor(_scoreText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, top - 20f), new Vector2(500f, 110f));
            _streakText = Lbl(go.transform, "Streak", "", 44, FontStyle.Bold, new Color(1f, 0.9f, 0.4f));
            Anchor(_streakText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, top - 120f), new Vector2(500f, 60f));

            for (var i = 0; i < _theme.settings.Lives; i++)
            {
                var h = Img(go.transform, "Heart" + i, new Color(1f, 0.3f, 0.4f));
                Anchor(h.rectTransform, new Vector2(0f, 1f), new Vector2(70f + i * 70f, top - 50f), new Vector2(46f, 46f));
                h.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                _hearts.Add(h);
            }

            var pause = Img(go.transform, "Pause", new Color(0f, 0f, 0f, 0.35f));
            pause.raycastTarget = true;
            Anchor(pause.rectTransform, new Vector2(1f, 1f), new Vector2(-80f, top - 50f), new Vector2(90f, 90f));
            var btn = pause.gameObject.AddComponent<Button>();
            btn.targetGraphic = pause;
            btn.onClick.AddListener(() => PauseRequested?.Invoke());
            var pl = Lbl(pause.transform, "Label", "II", 44, FontStyle.Bold, Color.white);
            Stretch(pl.rectTransform);

            var panel = Img(go.transform, "TargetPanel", new Color(0f, 0f, 0f, 0.4f));
            _targetPanel = panel.rectTransform;
            Anchor(_targetPanel, new Vector2(0.5f, 1f), new Vector2(0f, top - 270f), new Vector2(720f, 150f));
            _targetAccent = Img(panel.transform, "SwatchBack", Color.white);
            Anchor(_targetAccent.rectTransform, new Vector2(0f, 0.5f), new Vector2(95f, 0f), new Vector2(110f, 110f));
            _targetSwatch = Img(panel.transform, "Swatch", Color.white);
            Anchor(_targetSwatch.rectTransform, new Vector2(0f, 0.5f), new Vector2(95f, 0f), new Vector2(70f, 70f));
            _targetFind = Lbl(panel.transform, "Find", "TAP", 34, FontStyle.Bold, new Color(1f, 1f, 1f, 0.7f));
            _targetFind.alignment = TextAnchor.MiddleLeft;
            Anchor(_targetFind.rectTransform, new Vector2(0f, 0.5f), new Vector2(430f, 38f), new Vector2(520f, 50f));
            _targetName = Lbl(panel.transform, "Name", "", 58, FontStyle.Bold, Color.white);
            _targetName.alignment = TextAnchor.MiddleLeft;
            Anchor(_targetName.rectTransform, new Vector2(0f, 0.5f), new Vector2(430f, -22f), new Vector2(520f, 70f));
        }

        void RefreshHud()
        {
            if (_canvas == null || _session == null) return;
            _scoreText.text = _session.Score.ToString("N0");
            _streakText.text = _session.Streak >= 2 ? "streak x" + _session.Streak : "";
            for (var i = 0; i < _hearts.Count; i++)
                _hearts[i].color = i < _session.Lives ? new Color(1f, 0.3f, 0.4f) : new Color(1f, 1f, 1f, 0.18f);
        }

        void AnimateHud(float dt)
        {
            if (_canvas == null) return;
            if (_session != null && _scoreText != null && _scoreText.text != _session.Score.ToString("N0")) RefreshHud();
            if (_targetPulse > 0f)
            {
                _targetPulse = Mathf.Max(0f, _targetPulse - dt * 2.2f);
                _targetPanel.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(_targetPulse * Mathf.PI));
            }
            if (_damagePulse > 0f)
            {
                _damagePulse = Mathf.Max(0f, _damagePulse - dt * 2.5f);
                var c = _damage.color;
                c.a = _damagePulse * 0.35f;
                _damage.color = c;
            }
            for (var i = _floats.Count - 1; i >= 0; i--)
            {
                var f = _floats[i];
                f.Age += dt;
                var t = f.Age / 0.9f;
                if (t >= 1f) { Destroy(f.Rt.gameObject); _floats.RemoveAt(i); continue; }
                f.Rt.anchoredPosition += Vector2.up * (140f * dt);
                var c = f.Text.color;
                c.a = 1f - t * t;
                f.Text.color = c;
            }
        }

        void SpawnFloat(Vector2 screen, string text, Color color)
        {
            if (_canvas == null) return;
            var t = Lbl(_canvas.transform, "Float", text, 64, FontStyle.Bold, color);
            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(400f, 90f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_canvas.transform, screen, null, out var local);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = local;
            _floats.Add(new Float { Rt = rt, Text = t });
        }

        Text Lbl(Transform parent, string name, string text, int size, FontStyle style, Color color)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = t.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(2f, -3f);
            return t;
        }

        static Image Img(Transform parent, string name, Color color)
        {
            var i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            i.transform.SetParent(parent, false);
            i.color = color;
            i.raycastTarget = false;
            return i;
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Quiet(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
    }
}
