using System;
using System.Collections.Generic;
using Nixin.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    public sealed class PausePayload
    {
        public Action OnResume;
        public Action OnHome;
    }

    public sealed class PausePopup : UiView<PausePayload>
    {
        [SerializeField] Button _resume;
        [SerializeField] Button _home;
        PausePayload _payload;

        public override void Bind(PausePayload payload)
        {
            _payload = payload;
            SetCloseOnBackdrop(false);
            SetBackHandler(Resume);
        }

        void OnEnable()
        {
            _resume.onClick.AddListener(Resume);
            _home.onClick.AddListener(Home);
        }

        void OnDisable()
        {
            _resume.onClick.RemoveListener(Resume);
            _home.onClick.RemoveListener(Home);
        }

        void Resume() => _payload?.OnResume?.Invoke();
        void Home() => _payload?.OnHome?.Invoke();
    }
}
