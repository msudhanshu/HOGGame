using System;
using Game.Core.Circuit;
using UnityEngine;

namespace Game.Unity.Circuit
{
    /// <summary>Board colours. Swap the mask/silk set for blue, black or red boards without touching code.</summary>
    [Serializable]
    public sealed class CircuitPalette
    {
        [Header("Board")]
        public Color mask = Hex("#1F5E33");
        public Color maskShade = Hex("#174A28");
        public Color boardEdge = Hex("#C9B98A");
        public Color trace = Hex("#2F7A43");
        public Color traceHi = Hex("#3C9152");
        public Color silk = Hex("#EEF0E6");
        public Color hole = Hex("#141414");

        [Header("Copper & solder")]
        public Color tin = Hex("#B9BEC2");
        public Color tinHi = Hex("#F2F4F5");
        public Color copperBare = Hex("#C8743A");
        public Color coldPad = Hex("#7E7A70");
        public Color via = Hex("#9AA39A");

        [Header("Parts")]
        public Color lead = Hex("#C3C7CB");
        public Color resistorBody = Hex("#D9C08A");
        public Color resistorBodyHi = Hex("#EFDDB0");
        public Color diodeBody = Hex("#1C1C1E");
        public Color diodeBand = Hex("#D7DADD");
        public Color smdBody = Hex("#1A1A1C");
        public Color smdText = Hex("#E2E2E2");
        public Color ceramicBody = Hex("#B98A58");
        public Color capCan = Hex("#1D3E7C");
        public Color capTop = Hex("#C4CAD0");
        public Color capTopHi = Hex("#EDF0F3");
        public Color capStripe = Hex("#C9D3E4");
        public Color burnt = Hex("#2B1A12");
        public Color burntHot = Hex("#E2541B");
        public Color scorch = new Color(0.05f, 0.03f, 0.02f, 0.7f);
        public Color inductorBody = Hex("#34373C");
        public Color inductorRing = Hex("#B5713A");
        public Color icBody = Hex("#1E1F23");
        public Color icBodyHi = Hex("#2C2D33");
        public Color icText = Hex("#A6AAB0");
        public Color crystal = Hex("#C8CDD3");
        public Color crystalHi = Hex("#EEF1F4");
        public Color bulbSocket = Hex("#3A3A3E");
        public Color bulbGlass = new Color(0.86f, 0.9f, 0.93f, 0.92f);
        public Color filament = Hex("#5B4A3A");
        public Color jackBody = Hex("#2563A8");
        public Color jackScrew = Hex("#C9CED3");
        public Color[] leds = { Hex("#D3241C"), Hex("#2BB84A"), Hex("#E8C51A"), Hex("#2F6BE0"), Hex("#E8ECF0") };

        [Header("Lens dwell glow")]
        public Color glowTarget = new Color(0.25f, 0.62f, 1f, 0.95f);
        public Color glowOther = new Color(1f, 0.66f, 0.15f, 0.95f);

        [Header("Power glow")]
        public Color current = new Color(1f, 0.86f, 0.25f, 0.95f);
        public Color lit = new Color(1f, 0.93f, 0.55f, 0.9f);
        public Color shortFlash = new Color(1f, 0.3f, 0.12f, 0.95f);

        public static Color32 Band(BandColor b)
        {
            switch (b)
            {
                case BandColor.Black: return Hex("#161616");
                case BandColor.Brown: return Hex("#7A4520");
                case BandColor.Red: return Hex("#D12A1F");
                case BandColor.Orange: return Hex("#F07A12");
                case BandColor.Yellow: return Hex("#F5D31A");
                case BandColor.Green: return Hex("#2E9E3A");
                case BandColor.Blue: return Hex("#2455C9");
                case BandColor.Violet: return Hex("#8B3EC4");
                case BandColor.Grey: return Hex("#8B8D90");
                case BandColor.White: return Hex("#F5F5F5");
                case BandColor.Gold: return Hex("#C9A23A");
                default: return Hex("#C0C4C8");
            }
        }

        public Color Led(LedColor c) => leds != null && (int)c < leds.Length ? leds[(int)c] : Color.red;

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
