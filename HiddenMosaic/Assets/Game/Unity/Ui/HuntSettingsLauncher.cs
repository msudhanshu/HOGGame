using Nixin.Settings;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>Settings = the shared Nixin page (com.nixin.game.core, UI Toolkit overlay) tinted with the Chrono palette.</summary>
    public static class HuntSettingsLauncher
    {
        public const string ContactEmail = "support@nixinstudio.com";

        public static bool IsOpen => NixinSettings.IsOpen;

        public static void Show(System.Action onBack = null)
        {
            if (NixinSettings.IsOpen)
                return;
            NixinSettings.Theme = BuildTheme();
            NixinSettings.Show(BuildRequest(onBack));
        }

        public static void Hide() => NixinSettings.Hide();

        /// <summary>Android back: true when the settings page took the press.</summary>
        public static bool TryHandleBack() => NixinSettings.TryHandleBack();

        static SettingsRequest BuildRequest(System.Action onBack)
        {
            var sound = new SettingsSection { Heading = "SOUND" };
            sound.Toggles.Add(new SettingsToggleItem
            {
                Title = "Music",
                Value = HuntSettings.Music,
                OnChanged = v =>
                {
                    HuntSettings.Music = v;
                    HuntAudio.EnsureMusic();
                }
            });
            sound.Toggles.Add(new SettingsToggleItem
            {
                Title = "Sound effects",
                Value = HuntSettings.Sfx,
                OnChanged = v => HuntSettings.Sfx = v
            });
            sound.Toggles.Add(new SettingsToggleItem
            {
                Title = "Vibration",
                Value = HuntSettings.Haptics,
                OnChanged = v =>
                {
                    HuntSettings.Haptics = v;
                    if (v)
                        HuntHaptics.Medium();
                }
            });

            var request = new SettingsRequest
            {
                Title = "Settings",
                StudioName = "Nixin Studio",
                ContactEmail = ContactEmail,
                CopyrightText = HuntHomeScreen.GameTitle + " " + Application.version,
                OnBack = onBack
            };
            request.Sections.Add(sound);
            return request;
        }

        static SettingsPopupTheme BuildTheme()
        {
            var t = HuntUiTheme.Current;
            var theme = SettingsPopupTheme.Default();
            theme.useGradient = true;
            theme.backgroundGradientTop = t.bgTop;
            theme.backgroundGradientMid = HuntUiTheme.Hex("#081343");
            theme.backgroundGradientBottom = t.bgBottom;
            theme.backgroundColor = t.bgBottom;
            theme.headerColor = HuntUiTheme.WithAlpha(t.panelAlt, 0.95f);
            theme.cardColor = HuntUiTheme.WithAlpha(t.panelAlt, 0.9f);
            theme.cardBorder = HuntUiTheme.WithAlpha(t.glow, 0.45f);
            theme.toggleActiveColor = t.success;
            theme.toggleInactiveColor = t.locked;
            theme.textColor = t.ink;
            theme.mutedTextColor = t.inkSoft;
            theme.accentColor = t.accent;
            return theme;
        }
    }
}
