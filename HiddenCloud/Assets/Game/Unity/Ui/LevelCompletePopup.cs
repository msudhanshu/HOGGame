using System;
using System.Collections.Generic;
using Nixin.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    public sealed class LevelCompletePayload
    {
        public string Title;
        public int Score;
        public int Best;
        public bool NewBest;
        public bool HasNext;
        /// <summary>Overrides the primary button label.</summary>
        public string NextLabel;
        public Action OnNext;
        public Action OnHome;
    }

    public sealed class LevelCompletePopup : UiView<LevelCompletePayload>
    {
        [SerializeField] Text _title;
        [SerializeField] Text _score;
        [SerializeField] Text _best;
        [SerializeField] Button _next;
        [SerializeField] Text _nextLabel;
        [SerializeField] Button _home;
        LevelCompletePayload _payload;

        public override void Bind(LevelCompletePayload payload)
        {
            _payload = payload;
            SetCloseOnBackdrop(false);
            SetBackHandler(Home);
            if (payload == null) return;
            _title.text = payload.Title;
            _score.text = payload.Score.ToString("N0");
            _best.text = payload.NewBest ? "New best!" : $"Best {payload.Best:N0}";
            _nextLabel.text = !string.IsNullOrEmpty(payload.NextLabel) ? payload.NextLabel : payload.HasNext ? "NEXT SKY" : "HOME";
        }

        void OnEnable()
        {
            _next.onClick.AddListener(Next);
            _home.onClick.AddListener(Home);
        }

        void OnDisable()
        {
            _next.onClick.RemoveListener(Next);
            _home.onClick.RemoveListener(Home);
        }

        void Next()
        {
            if (_payload == null) return;
            if (_payload.HasNext) _payload.OnNext?.Invoke();
            else _payload.OnHome?.Invoke();
        }

        void Home() => _payload?.OnHome?.Invoke();
    }
}
