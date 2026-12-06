using System.Collections.Generic;
using Game.Core;
using Game.Core.Circuit;
using Nixin.Audio;
using Nixin.Pinhole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.Unity.Circuit
{
    /// <summary>
    /// Circuit repair bench (own lab scene): a generated PCB too dense for the naked eye. Sweep the
    /// magnifier, tap faults under the lens to solder / flip / swap, then hit POWER - current crawls out
    /// from the jack and stops at whatever is still broken. All loads lit = board repaired.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public sealed class CircuitHost : MonoBehaviour
    {
        const float MistakePenaltySeconds = 5f;
        const float PickRadiusInLens = 0.55f;
        const float MinPickRadius = 0.6f;

        [SerializeField] MosaicGlass glass;
        [SerializeField] CircuitLevelSet levelSet;
        [SerializeField] int levelIndex;
        [SerializeField] Color background = new Color(0.07f, 0.09f, 0.08f);

        readonly HuntLevelClock _clock = new HuntLevelClock();
        readonly List<RaycastResult> _uiHits = new List<RaycastResult>(8);

        CircuitHud _hud;
        CircuitLevel _level;
        CircuitRepairSession _session;
        CircuitBoardRenderer _renderer;
        CircuitPowerFx _fx;
        CircuitGlowFx _glow;
        int _dwellKey = int.MinValue;
        float _dwellTime;
        float _dwellNeeded = 0.6f;
        bool _glowTarget = true;
        bool _glowOther = true;
        GameObject _levelRoot;
        Material _material;
        bool _running;
        bool _gestureOnHud;
        bool _awaitingPower;
        int _attempt;
        int _lastTickSecond = -1;
        float _levelStartTime;
        /// <summary>Roadmap node this board was launched for; null = lab mode.</summary>
        HuntNode _node;
        int _continues;
        bool _adContinueUsed;

        public CircuitRepairSession Session => _session;
        public CircuitBoardRenderer BoardRenderer => _renderer;
        public bool Running => _running;
        /// <summary>Roadmap node this board was launched for (null in lab mode).</summary>
        public HuntNode CampaignNode => _node;
        public CircuitLevel Level => _level;
        bool Paused => HuntPopups.AnyOpen || (_hud != null && _hud.ModalOpen);

        void Start()
        {
            HuntUiInput.EnsureEventSystem();
            HuntAudio.EnsureMusic();
            HuntPopups.CloseAll();
            HuntPopups.Navigator.UnhandledBack = OnBack;

            if (glass == null)
                glass = GetComponent<MosaicGlass>();
            if (glass == null)
                glass = gameObject.AddComponent<MosaicGlass>();

            _hud = CircuitHud.Create();
            _hud.BackPressed += OnBack;
            _hud.PowerPressed += PowerOn;
            _material = MosaicGlass.PlainSpriteMaterial();
            HuntWallet.EnsureStarterGrant();
            _node = HuntModeCampaign.NodeFor(HuntNodeKind.Circuit);
            if (_node != null)
            {
                if (HuntRoadmapService.CircuitLevels != null)
                    levelSet = HuntRoadmapService.CircuitLevels;
                levelIndex = _node.ModeIndex;
            }

            LoadLevel(levelIndex);
        }

        void OnDestroy()
        {
            if (_hud != null)
                Destroy(_hud.gameObject);
        }

        // ------------------------------------------------------------------ level

        public void LoadLevel(int index)
        {
            HuntPopups.CloseAll();
            if (_hud != null)
                _hud.CloseModal();
            var count = levelSet != null ? levelSet.Count : CircuitLevelPresets.Count;
            levelIndex = ((index % count) + count) % count;
            _level = levelSet != null ? levelSet.Get(levelIndex) : CircuitLevelSet.Default(levelIndex);
            _attempt++;
            _lastTickSecond = -1;
            _awaitingPower = false;
            _continues = 0;

            var p = _level.generator.Clone();
            if (_level.newBoardOnRetry)
                p.Seed += _attempt - 1;
            CircuitBoardDef board;
            try
            {
                board = CircuitGenerator.Generate(p);
            }
            catch (System.InvalidOperationException e)
            {
                Debug.LogError("Circuit level " + _level.id + ": " + e.Message);
                HuntFlow.GoHome();
                return;
            }

            if (_levelRoot != null)
                Destroy(_levelRoot);
            _levelRoot = new GameObject("CircuitLevel");
            _levelRoot.transform.SetParent(transform, false);
            var palette = levelSet != null ? levelSet.palette : new CircuitPalette();
            _renderer = CircuitBoardRenderer.Create(_levelRoot.transform, board, palette, _material);
            _fx = CircuitPowerFx.Create(_renderer, _material);
            _glow = CircuitGlowFx.Create(_renderer, _material);
            var wave = _level.waves ?? new CircuitWaveOptions();
            _session = new CircuitRepairSession(board, CircuitWavePlan.Build(board, wave.waveSize, wave.waveCount, p.Seed));
            _dwellKey = int.MinValue;
            _dwellTime = 0f;
            _dwellNeeded = wave.dwellSeconds;
            _glowTarget = wave.glowTarget;
            _glowOther = wave.glowOther;
            _renderer.Redraw(_session.ActiveFaults);
            _hud.ShowWaves(_session.WavesEnabled);
            RefreshWaves();

            var cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.backgroundColor = background;
                FrameCamera(cam);
            }

            glass.SetRevealMode(false);
            glass.SetScanner(NixinScanners.Get(string.IsNullOrEmpty(_level.scanner) ? NixinScanners.Magnifier : _level.scanner));
            glass.SetGlassFogMode(false);
            glass.LiveZoom = true;
            glass.ApplyRules(0f, _level.glassRadius, _level.zoom);
            if (cam != null)
                glass.Bind(_levelRoot.transform, cam);

            _clock.Reset(_level.timeLimitSeconds);
            _running = true;
            _levelStartTime = Time.time;
            _hud.SetTitle(_level.title);
            _hud.SetPowerInteractable(true);
            RefreshHud();
            _hud.Banner(Pointer.current is Mouse ? "Hover to inspect, click a faulty part" : "Drag the lens, lift on a faulty part",
                HuntUiTheme.Current.ink, 2.6f);
            HuntAnalytics.LevelStart(_level.id, levelIndex, "circuit", _attempt, _level.timeLimitSeconds, board.Faults.Count);
        }

        void FrameCamera(Camera cam)
        {
            Canvas.ForceUpdateCanvases();
            var rect = _renderer.WorldRect;
            _hud.BarFractions(out var bottom, out var top);
            var play = Mathf.Max(0.3f, 1f - bottom - top);
            var size = Mathf.Max(rect.height / (2f * play * 0.97f), rect.width / (2f * Mathf.Max(0.1f, cam.aspect) * 0.95f));
            cam.orthographicSize = size;
            var y = rect.center.y - size * (bottom - top);
            cam.transform.position = new Vector3(rect.center.x, y, -10f);
        }

        void RefreshWaves()
        {
            if (!_session.WavesEnabled)
                return;
            var texts = new List<string>();
            var done = new List<bool>();
            string header;
            if (_session.InFinalSweep)
            {
                header = "FINAL SWEEP - unlisted faults remain. Remember the amber glows!";
                foreach (var id in _session.Extras)
                {
                    texts.Add("Unlisted fault");
                    done.Add(!_session.IsActive(id));
                }
            }
            else
            {
                header = "WAVE " + (_session.WaveIndex + 1) + " / " + _session.WaveCount + "  -  find these";
                foreach (var id in _session.CurrentTargets)
                {
                    texts.Add(CircuitFaultLabel.Text(_session.Board, _session.Board.Faults[id]));
                    done.Add(!_session.IsActive(id));
                }
            }

            _hud.SetWaves(header, texts, done);
        }

        void RefreshHud()
        {
            _hud.SetProgress(_session.FixedCount, _session.FaultCount, _session.Mistakes);
            _hud.SetTimer(_clock.Remaining, false);
        }

        // ------------------------------------------------------------------ loop

        void Update()
        {
            if (!_running || _session == null || Paused)
                return;

            TickClock();
            var pointer = Pointer.current;
            if (pointer == null || !_running)
                return;
            TickDwell();
            if (ReadFire(pointer))
                PickAtLens();
        }

        /// <summary>Mouse: click fires at the cursor. Touch: drag moves the lens, lifting fires at the lens centre.</summary>
        bool ReadFire(Pointer pointer)
        {
            if (pointer is Mouse)
                return pointer.press.wasPressedThisFrame && !PointerOverHud();
            if (pointer.press.wasPressedThisFrame)
                _gestureOnHud = PointerOverHud();
            return pointer.press.wasReleasedThisFrame && !_gestureOnHud;
        }

        bool PointerOverHud()
        {
            var es = EventSystem.current;
            if (es == null || Pointer.current == null)
                return false;
            var data = new PointerEventData(es) { position = Pointer.current.position.ReadValue() };
            _uiHits.Clear();
            es.RaycastAll(data, _uiHits);
            return _uiHits.Count > 0;
        }

        void TickClock()
        {
            if (!_clock.IsRunning)
                return;
            _clock.Tick(Time.deltaTime);
            var urgent = _clock.Remaining <= HuntRemoteConfig.UrgentThreshold;
            _hud.SetTimer(_clock.Remaining, urgent);
            var second = Mathf.CeilToInt(_clock.Remaining);
            if (urgent && second != _lastTickSecond && second > 0)
                HuntAudio.Clip(second <= 3 ? HuntTickSound.FinalTick : HuntTickSound.Tick);
            _lastTickSecond = second;
            if (_clock.IsExpired)
                TimedOut();
        }

        // ------------------------------------------------------------------ repairs

        CircuitPick LensPick(out Vector2 at)
        {
            at = _renderer.WorldToBoard(glass.GlassWorld);
            var radius = Mathf.Max(MinPickRadius, _renderer.WorldToBoardLength(glass.VisibleWorldRadius) * PickRadiusInLens);
            return CircuitPicker.Pick(_session.Board, at.x, at.y, radius);
        }

        /// <summary>Rest the lens on a faulty part for the dwell time to get a glow: blue = this wave's target, amber = another fault.</summary>
        void TickDwell()
        {
            if (!_session.WavesEnabled || Paused)
            {
                StopDwell();
                return;
            }

            var pick = LensPick(out _);
            var fault = _session.FaultFor(pick);
            if (fault == null || !_session.IsActive(fault.Id))
            {
                StopDwell();
                return;
            }

            var key = fault.Id;
            if (key != _dwellKey)
            {
                StopDwell();
                _dwellKey = key;
                return;
            }

            _dwellTime += Time.deltaTime;
            if (_dwellTime < _dwellNeeded || _glow.Visible)
                return;
            var cls = _session.Classify(fault.Id);
            var target = cls == CircuitGlowClass.Target;
            if (target ? !_glowTarget : !_glowOther)
                return;
            if (fault.Kind == CircuitFaultKind.TraceGap)
            {
                CircuitPicker.GapCenter(_session.Board, fault, out var gx, out var gy);
                _glow.ShowGap(gx, gy, target);
            }
            else
            {
                _glow.ShowPart(_session.Board.Parts[fault.PartId].Body, target);
            }
        }

        void StopDwell()
        {
            _dwellKey = int.MinValue;
            _dwellTime = 0f;
            if (_glow != null && _glow.Visible)
                _glow.Hide();
        }

        void PickAtLens()
        {
            var pick = LensPick(out var at);
            var outcome = _session.Pick(pick, out var fault);
            var theme = HuntUiTheme.Current;
            switch (outcome)
            {
                case CircuitPickOutcome.Nothing:
                    break;
                case CircuitPickOutcome.AlreadyFixed:
                    _hud.Banner("Already repaired", theme.inkSoft, 1.2f);
                    break;
                case CircuitPickOutcome.NotYet:
                    HuntAudio.Sfx(NixinAudio.Click, 0.6f, 0.8f);
                    _hud.Banner("Not on your list yet", theme.inkSoft, 1.4f);
                    break;
                case CircuitPickOutcome.Mistake:
                    Mistake(at, "That part looks fine");
                    break;
                case CircuitPickOutcome.Fixed:
                    Repaired(fault);
                    break;
                case CircuitPickOutcome.NeedsChoice:
                    HuntAudio.Sfx(NixinAudio.Click);
                    var part = _session.Board.Parts[fault.PartId];
                    _hud.ShowTray(part, fault, choice => OnTrayPick(fault, choice), null);
                    break;
            }
        }

        void OnTrayPick(CircuitFaultDef fault, int choice)
        {
            if (_session.Choose(fault.Id, choice))
            {
                _hud.CloseModal();
                Repaired(fault);
                return;
            }

            _hud.CloseModal();
            var part = _session.Board.Parts[fault.PartId];
            Mistake(new Vector2(part.Body.CenterX, part.Body.CenterY),
                fault.Kind == CircuitFaultKind.WrongResistor ? "Wrong value - read the bands again" : "Wrong capacitor value");
        }

        void Mistake(Vector2 boardPos, string message)
        {
            _clock.Tick(MistakePenaltySeconds);
            _fx.Burst(boardPos, HuntUiTheme.Current.danger, 10, 2.5f);
            HuntAudio.Sfx(NixinAudio.Error);
            HuntHaptics.Light();
            _hud.Banner(message + "  -" + MistakePenaltySeconds.ToString("0") + "s", HuntUiTheme.Current.danger, 1.6f);
            RefreshHud();
        }

        void Repaired(CircuitFaultDef fault)
        {
            _renderer.Redraw(_session.ActiveFaults);
            StopDwell();
            RefreshWaves();
            var board = _session.Board;
            Vector2 at;
            string message;
            switch (fault.Kind)
            {
                case CircuitFaultKind.TraceGap:
                    CircuitPicker.GapCenter(board, fault, out var gx, out var gy);
                    at = new Vector2(gx, gy);
                    message = "Trace soldered!";
                    break;
                case CircuitFaultKind.ColdJoint:
                    var pad = board.Parts[fault.PartId].Pads[fault.PadIndex].At;
                    at = new Vector2(pad.X, pad.Y);
                    message = "Joint re-soldered on " + board.Parts[fault.PartId].RefDes;
                    break;
                case CircuitFaultKind.ReversedPolarity:
                    at = Center(board.Parts[fault.PartId]);
                    message = board.Parts[fault.PartId].RefDes + " flipped the right way";
                    break;
                case CircuitFaultKind.WrongResistor:
                    at = Center(board.Parts[fault.PartId]);
                    message = board.Parts[fault.PartId].RefDes + " swapped to " + board.Parts[fault.PartId].Value;
                    break;
                default:
                    at = Center(board.Parts[fault.PartId]);
                    message = "Fresh capacitor fitted";
                    break;
            }

            _fx.Burst(at, new Color(1f, 0.85f, 0.45f), 26, 4.5f);
            HuntAudio.Sfx(NixinAudio.Confirm, 1.1f);
            HuntHaptics.Medium();
            _hud.Punch(false);
            RefreshHud();
            HuntAnalytics.Found(_level.id, fault.Kind.ToString(), Time.time - _levelStartTime);
            if (_session.AllFixed)
            {
                _hud.Banner("Everything looks right - hit POWER!", HuntUiTheme.Current.success, 3f);
                _hud.Punch(true);
            }
            else if (_session.LastEvent == CircuitWaveEvent.WaveAdvanced)
            {
                _hud.Banner("Wave " + (_session.WaveIndex + 1) + " / " + _session.WaveCount + "!", HuntUiTheme.Current.success, 2f);
                _hud.PopWaves();
            }
            else if (_session.LastEvent == CircuitWaveEvent.FinalSweep)
            {
                _hud.Banner("Final sweep - something else is still wrong", HuntUiTheme.Current.accent, 3f);
                _hud.PopWaves();
            }
            else
            {
                _hud.Banner(message, HuntUiTheme.Current.success, 1.6f);
            }
        }

        static Vector2 Center(CircuitPartDef p) => new Vector2(p.Body.CenterX, p.Body.CenterY);

        // ------------------------------------------------------------------ power

        void PowerOn()
        {
            if (!_running || _awaitingPower || Paused)
                return;
            var result = _session.PowerOn();
            _fx.Play(result, _session.ActiveFaults);
            _awaitingPower = true;
            HuntAudio.Sfx(NixinAudio.Click, 0.8f);
            HuntHaptics.Light();

            var theme = HuntUiTheme.Current;
            if (result.Shorted)
            {
                HuntAudio.Sfx(NixinAudio.Buzzer);
                HuntHaptics.Heavy();
                _hud.Banner("SHORT CIRCUIT! Something is shorting + to -", theme.danger, 2.6f);
                HuntTweener.Delay(this, 1.2f, () => _awaitingPower = false);
                return;
            }

            HuntTweener.Delay(this, _fx.TravelSeconds + 0.5f, () =>
            {
                _awaitingPower = false;
                if (!_running)
                    return;
                if (result.AllLit)
                {
                    Won();
                    return;
                }

                var dim = false;
                foreach (var kv in result.Loads)
                    dim |= kv.Value == LoadState.Dim;
                var lit = result.LitCount;
                var total = result.Loads.Count;
                HuntAudio.Sfx(NixinAudio.Error, 0.8f, 0.7f);
                _hud.Banner(dim
                        ? lit + "/" + total + " lit - one is flickering: wrong resistor value?"
                        : lit + "/" + total + " lit - current stops at a fault. Follow the glow!",
                    theme.accent, 3f);
            });
        }

        void Won()
        {
            _running = false;
            StopDwell();
            _clock.Stop();
            _hud.SetPowerInteractable(false);
            HuntAudio.Sfx(NixinAudio.Win);
            HuntHaptics.Medium();
            var elapsed = Time.time - _levelStartTime;
            HuntAnalytics.LevelComplete(_level.id, levelIndex, _attempt, elapsed, _session.Mistakes);
            _hud.Banner("BOARD REPAIRED!", HuntUiTheme.Current.success, 3f);
            var stars = _continues > 0
                ? 1
                : Mathf.Max(1, HuntEconomyRules.StarsFor(_clock.RemainingFraction, 0, HuntWallet.Tuning) - (_session.Mistakes >= 3 ? 1 : 0));
            if (_node != null)
            {
                var payload = HuntModeCampaign.Win(_node, stars, _clock.Remaining, "Board Repaired!", ExitToHome);
                HuntTweener.Delay(this, 1.8f, () => HuntPopups.Win(payload));
                return;
            }

            HuntTweener.Delay(this, 1.8f, () => HuntPopups.Win(new HuntWinPayload
            {
                Title = "Board Repaired!",
                Stars = stars,
                Coins = 0,
                CanDouble = false,
                RequestDouble = done => done(0),
                TimeLeftSeconds = _clock.Remaining,
                NextLabel = "NEXT",
                OnNext = NextLevel,
                OnHome = ExitToHome
            }));
        }

        void TimedOut()
        {
            _running = false;
            _clock.Stop();
            _hud.CloseModal();
            HuntAudio.Sfx(NixinAudio.Fail);
            HuntHaptics.Heavy();
            HuntAnalytics.LevelFail(_level.id, levelIndex, _attempt, "time_out", Time.time - _levelStartTime,
                _session.FixedCount, _session.FaultCount, _session.Mistakes);
            HuntTweener.Delay(this, 0.6f, ShowFail);
        }

        void ShowFail()
        {
            if (_node != null)
            {
                HuntPopups.Fail(HuntModeCampaign.Fail(_session.FixedCount, _session.FaultCount, _continues, _adContinueUsed,
                    (seconds, ad) =>
                    {
                        _adContinueUsed |= ad;
                        _continues++;
                        Continue(seconds);
                    }, ShowFail, Restart, ExitToHome));
                return;
            }

            HuntPopups.Fail(new HuntFailPayload
            {
                Found = _session.FixedCount,
                Total = _session.FaultCount,
                ContinueCost = 0,
                ContinueSeconds = 30f,
                OnContinueCoins = () => Continue(30f),
                OnRetry = Restart,
                OnHome = ExitToHome
            });
        }

        /// <summary>Lab build: continues are free. Campaign: paid / ad via HuntModeCampaign.Fail.</summary>
        void Continue(float seconds)
        {
            _clock.AddTime(seconds);
            _running = true;
            _lastTickSecond = -1;
            RefreshHud();
            _hud.Banner("+" + Mathf.RoundToInt(seconds) + "s", HuntUiTheme.Current.success, 1.2f);
        }

        void Restart()
        {
            HuntAnalytics.LevelRestart(_level.id, levelIndex, _attempt);
            LoadLevel(levelIndex);
        }

        void NextLevel() => LoadLevel(levelIndex + 1);

        void OnBack()
        {
            if (_hud != null && _hud.ModalOpen)
            {
                _hud.CloseModal();
                return;
            }

            ExitToHome();
        }

        void ExitToHome()
        {
            if (_running && _session != null)
                HuntAnalytics.LevelExit(_level.id, levelIndex, Time.time - _levelStartTime, _session.FixedCount, _session.FaultCount);
            HuntFlow.GoHome();
        }

        // ------------------------------------------------------------------ test hooks

        /// <summary>Repairs every fault through the session (smoke tests / debug).</summary>
        public void DebugFixAll()
        {
            for (var pass = 0; pass <= _session.FaultCount && !_session.AllFixed; pass++)
            {
                foreach (var f in _session.Board.Faults)
                {
                    if (!_session.IsActive(f.Id))
                        continue;
                    if (f.NeedsChoice)
                        _session.Choose(f.Id, f.CorrectChoice);
                    else
                        _session.Pick(f.Kind == CircuitFaultKind.TraceGap
                            ? new CircuitPick { Kind = CircuitPickKind.TraceGap, FaultId = f.Id, PartId = -1 }
                            : new CircuitPick { Kind = CircuitPickKind.Part, PartId = f.PartId, FaultId = -1 }, out _);
                }
            }

            RefreshWaves();
            _renderer.Redraw(_session.ActiveFaults);
            RefreshHud();
        }

        public void DebugPower() => PowerOn();
    }
}
