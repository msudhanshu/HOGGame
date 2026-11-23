using System.Collections;
using Game.Core.Sky;
using Nixin.Audio;
using Nixin.Ui;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Runs the sky scene: owns the Core session, feeds field events to the cloud renderer, turns taps
    /// into <see cref="SkySession.Tap"/>, and drives HUD, home screen and popups. On the home screen the
    /// sky keeps drifting (no patterns) as a calm backdrop.
    /// </summary>
    public sealed class SkyDirector : MonoBehaviour
    {
        [Header("Content")]
        [SerializeField] SkyLevelPack _pack;

        [Header("Scene")]
        [SerializeField] Camera _camera;
        [SerializeField] CloudQuadRenderer _cloudRenderer;
        [SerializeField] StarFieldRenderer _starRenderer;
        [SerializeField] FractalRenderer _fractalRenderer;
        [SerializeField] Material _fractalMaterial;
        [SerializeField] SkyBackdrop _backdrop;
        [SerializeField] WispField _wisps;
        [SerializeField] SkyHud _hud;
        [SerializeField] PipeDiveController _pipe;
        [SerializeField] PcbDiveController _pcb;
        [SerializeField] AudioSource _sfx;

        [Header("UI prefabs")]
        [SerializeField] HomeScreen _homePrefab;
        [SerializeField] PausePopup _pausePrefab;
        [SerializeField] LevelCompletePopup _completePrefab;

        [Header("Feel")]
        [SerializeField, Min(0f)] float _swayDegrees = 1.6f;
        [SerializeField, Min(0f)] float _completeDelay = 1.8f;

        ICloudRenderer _renderer;
        ShapeSilhouettes _silhouettes;
        ConstellationIcons _icons;
        FractalIcons _fractalIcons;
        UiNavigator _nav;
        SkySession _session;
        int _levelIndex;
        bool _playing;
        bool _paused;
        bool _pipeActive;
        bool _pcbActive;

        public SkySession Session => _session;
        public bool Playing => _playing;

        void Start()
        {
            Application.targetFrameRate = 60;
            _renderer = _cloudRenderer;
            _silhouettes = new ShapeSilhouettes(_pack.shapes);
            _icons = new ConstellationIcons(_pack.constellations);
            _fractalIcons = new FractalIcons(_pack.fractals, _fractalMaterial);
            _nav = UiNavigator.Ensure();
            _nav.Register(_homePrefab, UiKind.Screen);
            _nav.Register(_pausePrefab, UiKind.Popup);
            _nav.Register(_completePrefab, UiKind.Popup);
            _nav.UnhandledBack = OnUnhandledBack;
            _hud.PauseClicked += OpenPause;
            _hud.BlendChanged += OnBlendChanged;
            OnBlendChanged(_hud.Blend);
            if (_pipe != null)
            {
                _pipe.Ended += OnRideEnded;
                _pipe.Tapped += OnPipeTapped;
                _pipe.PauseRequested += OpenPause;
            }
            if (_pcb != null)
            {
                _pcb.Ended += OnRideEnded;
                _pcb.Tapped += OnPcbTapped;
                _pcb.PauseRequested += OpenPause;
            }
            ShowHome();
        }

        void OnDestroy()
        {
            if (_hud != null)
            {
                _hud.PauseClicked -= OpenPause;
                _hud.BlendChanged -= OnBlendChanged;
            }
            if (_nav != null && _nav.UnhandledBack == OnUnhandledBack) _nav.UnhandledBack = null;
            if (_pipe != null)
            {
                _pipe.Ended -= OnRideEnded;
                _pipe.Tapped -= OnPipeTapped;
                _pipe.PauseRequested -= OpenPause;
            }
            if (_pcb != null)
            {
                _pcb.Ended -= OnRideEnded;
                _pcb.Tapped -= OnPcbTapped;
                _pcb.PauseRequested -= OpenPause;
            }
            Unbind();
            _silhouettes?.Release();
            _icons?.Release();
            _fractalIcons?.Release();
        }

        void Update()
        {
            if (_session == null) return;

            if (!_paused) _session.Tick(Time.deltaTime);
            var field = _session.Field;
            foreach (var c in field.Clouds) _renderer.Sync(c, field.Coherence(c.Depth));

            Sway();

            if (_playing && !_paused && !_nav.IsBlocking && SkyTapInput.TryGetTap(out var pos))
                _session.Tap(_renderer.TryPick(pos, out var id) ? id : 0);
        }

        // ---- flow -------------------------------------------------------------------------------

        public void ShowHome()
        {
            StopAllCoroutines();
            _playing = false;
            _paused = false;
            _hud.Hide();
            var unlocked = Mathf.Min(SkyProgress.Unlocked, _pack.Count - 1);
            if (IsRide(_pack.At(unlocked).mode)) unlocked = FirstSkyLevel();
            StartFlight(unlocked, menu: true);

            var payload = new HomePayload { OnPlay = Play };
            for (var i = 0; i < _pack.Count; i++)
            {
                var lvl = _pack.At(i);
                payload.Levels.Add(new HomeLevelInfo
                {
                    Title = lvl.displayName,
                    Subtitle = lvl.theme != null ? lvl.theme.displayName : "",
                    Locked = !_pack.unlockAll && !SkyProgress.IsUnlocked(i),
                    Best = SkyProgress.Best(lvl.id),
                });
            }
            _nav.Open<HomeScreen, HomePayload>(payload);
        }

        public void Play(int index)
        {
            if (_pack.At(index) == null) return;
            StopAllCoroutines();
            Click();
            _nav.CloseAllPopups();
            _nav.Close(); // the home screen
            if (_pack.At(index).mode == LevelMode.Pipe)
            {
                PlayPipe(index);
                return;
            }
            if (_pack.At(index).mode == LevelMode.Pcb)
            {
                PlayPcb(index);
                return;
            }
            StartFlight(index, menu: false);
            _playing = true;
            _paused = false;
            var def = _session.Def;
            if (def.Mode == LevelMode.Stars)
                _hud.Show(def, _pack.At(index).displayName, _icons.Get, _pack.constellations != null ? _pack.constellations.NameFor : null);
            else if (def.Mode == LevelMode.Fractals)
            {
                _hud.Show(def, _pack.At(index).displayName, _fractalIcons.Get, _pack.fractals != null ? _pack.fractals.NameFor : null);
            }
            else
                _hud.Show(def, _pack.At(index).displayName, _pack.shapes.SpriteFor, null);
        }

        int FirstSkyLevel()
        {
            for (var i = 0; i < _pack.Count; i++)
                if (!IsRide(_pack.At(i).mode)) return i;
            return 0;
        }

        static bool IsRide(LevelMode m) => m == LevelMode.Pipe || m == LevelMode.Pcb;

        void PlayPcb(int index)
        {
            var asset = _pack.At(index);
            if (_pcb == null || asset.pcbTheme == null) return;
            HideSkyForRide(index);
            _pcbActive = true;
            _playing = true;
            _paused = false;
            _pcb.Begin(asset.pcbTheme, asset.seed != 0 ? asset.seed : Random.Range(1, int.MaxValue));
        }

        void HideSkyForRide(int index)
        {
            Unbind();
            _renderer?.Clear();
            _levelIndex = index;
            if (_cloudRenderer != null) _cloudRenderer.gameObject.SetActive(false);
            if (_starRenderer != null) _starRenderer.gameObject.SetActive(false);
            if (_fractalRenderer != null) _fractalRenderer.gameObject.SetActive(false);
            if (_wisps != null) _wisps.gameObject.SetActive(false);
            if (_backdrop != null) _backdrop.gameObject.SetActive(false);
            _hud.Hide();
        }

        void PlayPipe(int index)
        {
            var asset = _pack.At(index);
            if (_pipe == null || asset.pipeTheme == null) return;
            Unbind();
            _renderer?.Clear();
            _levelIndex = index;
            if (_cloudRenderer != null) _cloudRenderer.gameObject.SetActive(false);
            if (_starRenderer != null) _starRenderer.gameObject.SetActive(false);
            if (_fractalRenderer != null) _fractalRenderer.gameObject.SetActive(false);
            if (_wisps != null) _wisps.gameObject.SetActive(false);
            if (_backdrop != null) _backdrop.gameObject.SetActive(false);
            _hud.Hide();
            _pipeActive = true;
            _playing = true;
            _paused = false;
            _pipe.Begin(asset.pipeTheme, asset.seed != 0 ? asset.seed : Random.Range(1, int.MaxValue));
        }

        void StartFlight(int index, bool menu)
        {
            if (_pipeActive)
            {
                _pipe.End();
                _pipeActive = false;
            }
            if (_pcbActive)
            {
                _pcb.End();
                _pcbActive = false;
            }
            if (_backdrop != null) _backdrop.gameObject.SetActive(true);
            Unbind();
            _renderer?.Clear();
            _levelIndex = index;
            var asset = _pack.At(index);
            var def = asset.ToLevelDef();
            var stars = def.Mode == LevelMode.Stars && _starRenderer != null;
            var fractals = def.Mode == LevelMode.Fractals && _fractalRenderer != null;
            _renderer = fractals ? (ICloudRenderer)_fractalRenderer : stars ? _starRenderer : _cloudRenderer;
            var clouds = !stars && !fractals;
            if (_cloudRenderer != null) _cloudRenderer.gameObject.SetActive(clouds);
            if (_starRenderer != null) _starRenderer.gameObject.SetActive(stars);
            if (_fractalRenderer != null) _fractalRenderer.gameObject.SetActive(fractals);
            if (stars) _starRenderer.SetFlightSpeed(def.FlightSpeed);
            if (menu) def.Seed = Random.Range(1, int.MaxValue);

            _session = new SkySession(def);
            _session.Field.PatternsEnabled = !menu;
            _session.Field.Spawned += _renderer.Spawn;
            _session.Field.Removed += OnRemoved;
            _session.Tapped += OnTapped;
            _session.Completed += OnCompleted;

            _backdrop.Apply(asset.theme, _camera);
            if (_wisps != null)
            {
                if (!clouds) _wisps.gameObject.SetActive(false);
                else _wisps.Begin(asset.theme, def.FlightSpeed, def.FarDepth, def.NearDepth, def.SpreadX, def.SpreadY);
            }
            _renderer.Begin(new CloudRenderContext
            {
                Camera = _camera,
                Shapes = _silhouettes,
                Theme = asset.theme,
                FarDepth = def.FarDepth,
                NearDepth = def.NearDepth,
            });
            _session.Start();
        }

        void Unbind()
        {
            if (_session == null) return;
            _session.Field.Spawned -= _renderer.Spawn;
            _session.Field.Removed -= OnRemoved;
            _session.Tapped -= OnTapped;
            _session.Completed -= OnCompleted;
            _session = null;
        }

        void OnRemoved(CloudInstance c) => _renderer.Despawn(c.Id);

        void OpenPause()
        {
            if (!_playing || _paused) return;
            if (_pipeActive) { if (_pipe == null || !_pipe.Running) return; }
            else if (_pcbActive) { if (_pcb == null || !_pcb.Running) return; }
            else if (_session == null || _session.IsComplete) return;
            _paused = true;
            if (_pipeActive) _pipe.Paused = true;
            if (_pcbActive) _pcb.Paused = true;
            Sfx(NixinAudio.Pause);
            _nav.Open<PausePopup, PausePayload>(new PausePayload
            {
                OnResume = () => { Click(); _nav.Close(); _paused = false; if (_pipeActive) _pipe.Paused = false; if (_pcbActive) _pcb.Paused = false; },
                OnHome = () => { Click(); _nav.CloseAllPopups(); ShowHome(); },
            });
        }

        void OnBlendChanged(float v)
        {
            if (_cloudRenderer != null) _cloudRenderer.ShapeBlend = v;
            if (_starRenderer != null) _starRenderer.ShapeBlend = v;
            if (_fractalRenderer != null) _fractalRenderer.ShapeBlend = v;
        }

        void OnUnhandledBack()
        {
            if (_playing) OpenPause();
            else AppShell.Minimize();
        }

        // ---- feedback ---------------------------------------------------------------------------

        void OnTapped(TapResult r)
        {
            var theme = _pack.At(_levelIndex).theme;
            var hasCenter = _renderer.TryGetCenter(r.CloudId, out var center);
            switch (r.Kind)
            {
                case TapKind.Found:
                    _renderer.MarkFound(r.CloudId);
                    _hud.SetScore(_session.Score);
                    _hud.SetRemaining(r.ShapeId, _session.Remaining(r.ShapeId));
                    if (hasCenter)
                        _hud.Float(_camera, center, $"{ShapeName(r.ShapeId)}!  +{r.Delta}",
                            theme != null ? theme.accent : Color.yellow, 1.2f);
                    Sfx(NixinAudio.Confirm);
                    break;
                case TapKind.WrongShape:
                case TapKind.Plain:
                    _renderer.MarkWrong(r.CloudId);
                    _hud.SetScore(_session.Score);
                    if (hasCenter)
                        _hud.Float(_camera, center, r.Delta < 0 ? r.Delta.ToString() : _session.Def.Mode == LevelMode.Stars ? "just stars" : _session.Def.Mode == LevelMode.Fractals ? "not it" : "just a cloud",
                            new Color(1f, 1f, 1f, 0.75f), 0.85f);
                    Sfx(NixinAudio.Cancel);
                    break;
            }
        }

        string ShapeName(string id) =>
            _session.Def.Mode == LevelMode.Stars && _pack.constellations != null ? _pack.constellations.NameFor(id)
            : _session.Def.Mode == LevelMode.Fractals && _pack.fractals != null ? _pack.fractals.NameFor(id)
            : _pack.shapes.NameFor(id);

        void OnPipeTapped(Game.Core.Pipe.PipeTapResult r) =>
            Sfx(r.Kind == Game.Core.Pipe.PipeTapKind.Hit ? NixinAudio.Confirm : NixinAudio.Cancel);

        void OnPcbTapped(Game.Core.Pcb.PcbTapResult r) =>
            Sfx(r.Kind == Game.Core.Pcb.PcbTapKind.Hit ? NixinAudio.Confirm : NixinAudio.Cancel);

        /// <summary>A ride mode (pipe or PCB) finished: save, then offer "dive again".</summary>
        void OnRideEnded(PipeRunResult r)
        {
            var index = _levelIndex;
            var asset = _pack.At(index);
            var prevBest = SkyProgress.Best(asset.id);
            SkyProgress.Complete(index, asset.id, r.Score);
            _playing = false;
            Sfx(r.Score > prevBest ? NixinAudio.Win : NixinAudio.Cancel);
            _nav.Open<LevelCompletePopup, LevelCompletePayload>(new LevelCompletePayload
            {
                Title = asset.displayName + "\n" + Mathf.RoundToInt(r.Metres) + " m  -  " + r.Hits + " found",
                Score = r.Score,
                Best = Mathf.Max(prevBest, r.Score),
                NewBest = r.Score > prevBest,
                HasNext = true,
                NextLabel = "DIVE AGAIN",
                OnNext = () => { Click(); _nav.CloseAllPopups(); if (asset.mode == LevelMode.Pcb) PlayPcb(index); else PlayPipe(index); _playing = true; },
                OnHome = () => { Click(); _nav.CloseAllPopups(); ShowHome(); },
            });
        }

        void OnCompleted() => StartCoroutine(CompleteAfterDelay());

        IEnumerator CompleteAfterDelay()
        {
            var index = _levelIndex;
            var asset = _pack.At(index);
            var score = _session.Score;
            var prevBest = SkyProgress.Best(asset.id);
            SkyProgress.Complete(index, asset.id, score);
            yield return new WaitForSeconds(_completeDelay);

            _playing = false;
            Sfx(NixinAudio.Win);
            var hasNext = index + 1 < _pack.Count;
            _nav.Open<LevelCompletePopup, LevelCompletePayload>(new LevelCompletePayload
            {
                Title = asset.displayName,
                Score = score,
                Best = Mathf.Max(prevBest, score),
                NewBest = score > prevBest,
                HasNext = hasNext,
                OnNext = () => Play(index + 1),
                OnHome = () => { Click(); _nav.CloseAllPopups(); ShowHome(); },
            });
        }

        void Sway()
        {
            if (_camera == null) return;
            var t = Time.time;
            _camera.transform.localRotation = Quaternion.Euler(
                Mathf.Sin(t * 0.071f) * _swayDegrees,
                Mathf.Sin(t * 0.053f + 1.3f) * _swayDegrees * 1.2f,
                Mathf.Sin(t * 0.041f + 2.1f) * _swayDegrees * 0.8f);
        }

        void Click() => Sfx(NixinAudio.Click);

        void Sfx(string clip)
        {
            if (_sfx == null) return;
            var c = NixinAudio.Load(clip);
            if (c != null) _sfx.PlayOneShot(c, 0.7f);
        }
    }
}
