using System;
using System.Collections.Generic;
using Nixin.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    public sealed class HomeLevelInfo
    {
        public string Title;
        public string Subtitle;
        public bool Locked;
        public int Best;
    }

    public sealed class HomePayload
    {
        public List<HomeLevelInfo> Levels = new List<HomeLevelInfo>();
        public Action<int> OnPlay;
    }

    /// <summary>Title and level list over the drifting sky.</summary>

    public sealed class HomeScreen : UiView<HomePayload>
    {
        [SerializeField] RectTransform _list;
        [SerializeField] Button _levelTemplate;

        readonly List<Button> _buttons = new List<Button>();

        public override void Bind(HomePayload payload)
        {
            _levelTemplate.gameObject.SetActive(false);
            foreach (var b in _buttons) Destroy(b.gameObject);
            _buttons.Clear();
            if (payload == null) return;

            for (var i = 0; i < payload.Levels.Count; i++)
            {
                var info = payload.Levels[i];
                var index = i;
                var b = Instantiate(_levelTemplate, _list);
                b.gameObject.SetActive(true);
                b.name = "Level " + (i + 1);
                var texts = b.GetComponentsInChildren<Text>(true);
                if (texts.Length > 0) texts[0].text = info.Locked ? $"{i + 1}.  {info.Title}   (locked)" : $"{i + 1}.  {info.Title}";
                if (texts.Length > 1)
                    texts[1].text = info.Best > 0 ? $"{info.Subtitle}   ·   best {info.Best:N0}" : info.Subtitle;
                b.interactable = !info.Locked;
                b.onClick.AddListener(() => payload.OnPlay?.Invoke(index));
                _buttons.Add(b);
            }
        }
    }
}
