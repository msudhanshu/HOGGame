using System;
using System.Collections.Generic;
using Game.Core.Pcb;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Unity
{
    /// <summary>
    /// PCB Dive: endless first-person glide down a procedurally generated circuit-board corridor. Wires together the
    /// chunk pool (<see cref="PcbChunkManager"/>), the probe camera (<see cref="MicroCameraRig"/>), the rules
    /// (<see cref="PcbSession"/>) and a small HUD. SkyDirector hands over to this for
    /// <see cref="Game.Core.Sky.LevelMode.Pcb"/> levels.
    ///
    /// Game hooks: <see cref="PartSpawned"/> (a tappable part just appeared; its transform is yours to decorate or
    /// highlight), <see cref="ChunkRecycled"/> (a corridor chunk jumped to the front) and <see cref="Tapped"/>.
    /// Taps are matched by screen distance (forgiving on thumbs), not physics raycasts.
    /// </summary>
    public sealed class PcbDiveController : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [SerializeField] Material _boardMaterial;
        [SerializeField] Material _partsMaterial;
        [Tooltip("Bloom + vignette + depth of field for the tunnel; applied only while a PCB run is on.")]
        [SerializeField] VolumeProfile _postProfile;
        [SerializeField, Min(0f)] float _endDelay = 1.6f;

        sealed class View
        {
            public PcbSpawn Spawn;
            public Transform T;
            public MeshRenderer R;
            public MaterialPropertyBlock Mpb;
            public float BaseScale;
            public Vector3 Pos;
            public Quaternion Rot;
            public float Pop = -1f;
            public bool WasHit;
        }

        public event Action<PipeRunResult> Ended;
        public event Action<PcbTapResult> Tapped;
        public event Action PauseRequested;
        public event Action<PcbSpawn, Transform> PartSpawned;
        public event Action<int, float> ChunkRecycled;

        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int PhaseId = Shader.PropertyToID("_Phase");
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        PcbThemeAsset _theme;
        PcbSession _session;
        PcbChunkManager _chunks;
        MicroCameraRig _rig;
        PcbHud _hud;
        GameObject _root;
        GameObject _postGo;
        Material _boardMat, _partsMat;
        Mesh[] _speciesMeshes;
        readonly Dictionary<int, View> _views = new Dictionary<int, View>();
        readonly List<View> _dying = new List<View>();
        bool _running, _paused, _ended;
        float _endTimer, _distance, _coast;
        Color _savedBackground;
        CameraClearFlags _savedClear;

        public bool Running => _running;
        public PcbSession Session => _session;
        public bool Paused { get => _paused; set => _paused = value; }

        // ---- lifecycle --------------------------------------------------------------------------

        public void Begin(PcbThemeAsset theme, int seed)
        {
            End();
            if (theme == null || _camera == null || theme.species.Count < 2) return;
            _theme = theme;
            _ended = false;
            _endTimer = 0f;
            _paused = false;
            _distance = 0f;

            _savedClear = _camera.clearFlags;
            _savedBackground = _camera.backgroundColor;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = theme.background;

            _root = new GameObject("PcbWorld");
            var s = theme.settings;

            _boardMat = new Material(_boardMaterial) { name = "PcbBoard (run)" };
            _boardMat.SetColor("_Mask", theme.solderMask);
            _boardMat.SetColor("_Copper", theme.copper);
            _boardMat.SetColor("_Glow", theme.dataGlow);
            _boardMat.SetColor("_FadeColor", theme.background);
            _boardMat.SetFloat("_FadeStart", theme.fadeStart);
            _boardMat.SetFloat("_FadeEnd", theme.fadeEnd);
            _boardMat.SetFloat("_Pitch", theme.lanePitch);
            _boardMat.SetFloat("_TraceW", theme.traceWidth);
            _boardMat.SetFloat("_PulseSpeed", theme.pulseSpeed);
            _partsMat = new Material(_partsMaterial) { name = "PcbParts (run)" };
            _partsMat.SetColor("_FadeColor", theme.background);
            _partsMat.SetFloat("_FadeStart", theme.fadeStart);
            _partsMat.SetFloat("_FadeEnd", theme.fadeEnd);

            _speciesMeshes = new Mesh[theme.species.Count];
            for (var i = 0; i < _speciesMeshes.Length; i++)
            {
                var sp = theme.species[i];
                _speciesMeshes[i] = PcbPartMeshes.BuildSingle(sp.kind, sp.body, sp.accent);
            }

            _chunks = _root.AddComponent<PcbChunkManager>();
            _chunks.ChunkRecycled += OnChunkRecycled;
            _chunks.Begin(_boardMat, _partsMat, theme.chunkLength, theme.poolSize, s.CorridorWidth, s.CorridorHeight,
                theme.decorDensity, seed);

            _rig = _root.AddComponent<MicroCameraRig>();
            _rig.Begin(_camera, s.CorridorHeight * 0.5f, theme.fieldOfView, theme.fadeEnd + 25f, seed);

            if (_postProfile != null)
            {
                _postGo = new GameObject("PcbPost", typeof(Volume));
                _postGo.transform.SetParent(_root.transform, false);
                var vol = _postGo.GetComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 20f;
                vol.weight = 1f;
                vol.sharedProfile = _postProfile;
            }

            _session = new PcbSession(s, theme.species.Count, seed);
            _session.Spawned += OnSpawned;
            _session.Removed += OnRemoved;
            _session.TargetChanged += OnTargetChanged;
            _session.Over += OnOver;

            _hud = new PcbHud();
            _hud.Build(transform, s.Lives);
            _hud.PauseRequested += OnHudPause;
            _hud.Refresh(0, 0, s.Lives);
            OnTargetChanged(_session.TargetSpecies);
            _rig.Place(0f, 0f);
            _chunks.Tick(0f);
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
            if (_hud != null) { _hud.PauseRequested -= OnHudPause; _hud.Destroy(); _hud = null; }
            if (_chunks != null) _chunks.ChunkRecycled -= OnChunkRecycled;
            if (_rig != null) { _rig.End(); _rig = null; }
            if (_camera != null && _theme != null)
            {
                _camera.clearFlags = _savedClear;
                _camera.backgroundColor = _savedBackground;
            }
            _views.Clear();
            _dying.Clear();
            if (_root != null) Destroy(_root);
            _root = null;
            _chunks = null;
            _postGo = null;
            if (_boardMat != null) Destroy(_boardMat);
            if (_partsMat != null) Destroy(_partsMat);
            if (_speciesMeshes != null) foreach (var m in _speciesMeshes) if (m != null) Destroy(m);
            _speciesMeshes = null;
            _theme = null;
        }

        void OnDestroy() => End();

        void OnHudPause() => PauseRequested?.Invoke();
        void OnChunkRecycled(int index, float z) => ChunkRecycled?.Invoke(index, z);

        // ---- tappable parts ---------------------------------------------------------------------

        void OnSpawned(PcbSpawn sp)
        {
            var def = _theme.species[sp.Species];
            var go = new GameObject("Part_" + def.displayName, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = _speciesMeshes[sp.Species];
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _partsMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var s = _theme.settings;
            PcbPartMeshes.Place(sp.Surface, sp.Lane, sp.Z, s.CorridorWidth, s.CorridorHeight, out var pos, out var n);
            var v = new View
            {
                Spawn = sp, T = go.transform, R = mr, Mpb = new MaterialPropertyBlock(), BaseScale = sp.Scale,
                Pos = pos, Rot = PcbPartMeshes.Orient(n, sp.Yaw),
            };
            v.Mpb.SetFloat(GlowId, 1f);
            v.Mpb.SetFloat(PhaseId, sp.Id * 1.7f);
            v.Mpb.SetFloat(FlashId, 0f);
            mr.SetPropertyBlock(v.Mpb);
            go.transform.SetPositionAndRotation(pos, v.Rot);
            go.transform.localScale = Vector3.one * sp.Scale;
            _views[sp.Id] = v;
            PartSpawned?.Invoke(sp, go.transform);
        }

        void OnRemoved(PcbSpawn sp)
        {
            if (!_views.TryGetValue(sp.Id, out var v)) return;
            _views.Remove(sp.Id);
            if (v.Pop >= 0f) return; // the pop animation owns it now
            Destroy(v.T.gameObject);
        }

        void UpdateDying(float dt)
        {
            for (var i = _dying.Count - 1; i >= 0; i--)
            {
                var v = _dying[i];
                v.Pop += dt / 0.5f;
                var t = Mathf.Clamp01(v.Pop);
                float k;
                if (v.WasHit) k = t < 0.3f ? Mathf.Lerp(1f, 1.5f, t / 0.3f) : Mathf.Lerp(1.5f, 0f, (t - 0.3f) / 0.7f);
                else k = 1f - t * t;
                v.T.localScale = Vector3.one * (v.BaseScale * k);
                if (!v.WasHit) v.T.Rotate(0f, 540f * dt, 0f, Space.Self);
                if (t >= 1f)
                {
                    if (v.T != null) Destroy(v.T.gameObject);
                    _dying.RemoveAt(i);
                }
            }
        }

        // ---- frame loop -------------------------------------------------------------------------

        void Update()
        {
            if (!_running) return;
            var dt = Time.deltaTime;
            if (!_paused)
            {
                if (!_session.IsOver)
                {
                    _session.Tick(dt * _rig.SpeedScale(_session.Elapsed));
                    _distance = _session.Travelled;
                    _coast = _session.Speed;
                    if (SkyTapInput.TryGetTap(out var pos)) HandleTap(pos);
                }
                else
                {
                    _coast = Mathf.Lerp(_coast, 1.5f, dt * 2f);
                    _distance += _coast * dt;
                }
                UpdateDying(dt);
            }
            else UpdateDying(0f);

            _rig.Place(_distance, _paused ? 0f : dt);
            _chunks.Tick(_distance);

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
            _hud.Tick(dt);
        }

        void HandleTap(Vector2 screen)
        {
            var id = Pick(screen);
            var r = _session.Tap(id);
            if (r.Kind == PcbTapKind.Empty) return;
            if (_views.TryGetValue(id, out var v))
            {
                _views.Remove(id);
                v.Pop = 0f;
                v.WasHit = r.Kind == PcbTapKind.Hit;
                v.Mpb.SetFloat(FlashId, 0.85f);
                v.Mpb.SetColor(FlashColorId, v.WasHit ? new Color(0.7f, 1f, 0.7f) : new Color(1f, 0.3f, 0.3f));
                v.R.SetPropertyBlock(v.Mpb);
                _dying.Add(v);
            }
            if (r.Kind == PcbTapKind.Hit) _hud.SpawnFloat(screen, "+" + r.Delta, new Color(0.7f, 1f, 0.75f));
            else { _hud.SpawnFloat(screen, "nope", new Color(1f, 0.45f, 0.4f)); _hud.Damage(); }
            _hud.Refresh(_session.Score, _session.Streak, _session.Lives);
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
                var sp = _camera.WorldToScreenPoint(v.T.position + v.Rot * Vector3.up * (0.2f * v.BaseScale));
                if (sp.z < 0.4f || sp.z > _theme.fadeEnd) continue;
                var pxPerMetre = Screen.height / (2f * tan * sp.z);
                var r = Mathf.Max(Screen.height * 0.055f, v.BaseScale * 0.55f * pxPerMetre * 1.2f);
                var d = Vector2.Distance(screen, new Vector2(sp.x, sp.y)) / r;
                if (d > 1f) continue;
                var score = d + sp.z * 0.002f;
                if (score < bestScore) { bestScore = score; best = kv.Key; }
            }
            return best;
        }

        void OnTargetChanged(int species)
        {
            if (_hud == null || !_hud.Built) return;
            var def = _theme.species[species];
            _hud.SetTarget(def.displayName, def.body, def.accent);
        }

        void OnOver()
        {
            _hud.Refresh(_session.Score, _session.Streak, _session.Lives);
            _hud.Damage();
        }
    }
}
