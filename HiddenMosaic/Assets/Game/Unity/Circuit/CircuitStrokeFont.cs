using System.Collections.Generic;
using UnityEngine;

namespace Game.Unity.Circuit
{
    /// <summary>
    /// Tiny vector stroke font, the kind PCB silkscreen uses. Glyphs live on a 4×6 grid; each glyph is
    /// polylines of digit pairs "xy". Pure geometry, so it stays sharp at any magnifier zoom and costs no
    /// font asset or extra draw call.
    /// </summary>
    public static class CircuitStrokeFont
    {
        static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            ['0'] = "103041453616050110 1135",
            ['1'] = "152620 1030",
            ['2'] = "05162645440040",
            ['3'] = "05162645443313 334241301001",
            ['4'] = "30360242",
            ['5'] = "4606033342413000",
            ['6'] = "46160501103041423303",
            ['7'] = "064610",
            ['8'] = "13040516364544331302011030414233",
            ['9'] = "00304145361605041343",
            ['A'] = "0004264440 0242",
            ['B'] = "00063645443303 3342413000",
            ['C'] = "4536160501103041",
            ['D'] = "00063645413000",
            ['E'] = "40000646 0333",
            ['F'] = "000646 0333",
            ['G'] = "45361605011030414323",
            ['H'] = "0006 4046 0343",
            ['I'] = "1030 2026 1636",
            ['J'] = "0110203136 2646",
            ['K'] = "0006 4602 1340",
            ['L'] = "060040",
            ['M'] = "0006234640",
            ['N'] = "00064046",
            ['O'] = "103041453616050110",
            ['P'] = "00063645443303",
            ['Q'] = "103041453616050110 2240",
            ['R'] = "00063645443303 2340",
            ['S'] = "453616050413334241301001",
            ['T'] = "0646 2620",
            ['U'] = "060110304146",
            ['V'] = "062046",
            ['W'] = "0610233046",
            ['X'] = "0046 0640",
            ['Y'] = "062346 2320",
            ['Z'] = "06460040",
            ['+'] = "0343 2125",
            ['-'] = "1333",
            ['/'] = "0046",
            ['u'] = "0401103041 4440",
            ['k'] = "0600 3401 1230",
            ['n'] = "0004 0314344340",
            ['('] = "36141230",
            [')'] = "16343210",
        };

        static readonly Dictionary<char, Vector2[][]> Parsed = new Dictionary<char, Vector2[][]>();

        /// <summary>Advance per character in glyph units (4 wide + 2 spacing).</summary>
        const float Advance = 6f;
        const float GlyphHeight = 6f;

        public static float Width(string text, float height)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;
            return (text.Length * Advance - 2f) * height / GlyphHeight;
        }

        /// <summary>Draws <paramref name="text"/> with its bottom-left at (x, y) in the mesh's current frame.</summary>
        public static void Draw(CircuitMesh mesh, string text, float x, float y, float height, Color32 color, float stroke = 0f)
        {
            if (string.IsNullOrEmpty(text))
                return;
            var s = height / GlyphHeight;
            if (stroke <= 0f)
                stroke = height * 0.13f;
            var pen = x;
            var pts = new List<Vector2>(16);
            foreach (var raw in text)
            {
                var ch = Glyphs.ContainsKey(raw) ? raw : char.ToUpperInvariant(raw);
                if (ch == '.')
                {
                    mesh.Disc(pen + 2f * s, y + stroke * 0.5f, stroke * 0.7f, color);
                }
                else if (TryGlyph(ch, out var lines))
                {
                    foreach (var line in lines)
                    {
                        pts.Clear();
                        foreach (var p in line)
                            pts.Add(new Vector2(pen + p.x * s, y + p.y * s));
                        mesh.Polyline(pts, stroke, color);
                    }
                }

                pen += Advance * s;
            }
        }

        public static void DrawCentered(CircuitMesh mesh, string text, float cx, float cy, float height, Color32 color, float stroke = 0f)
        {
            Draw(mesh, text, cx - Width(text, height) * 0.5f, cy - height * 0.5f, height, color, stroke);
        }

        static bool TryGlyph(char ch, out Vector2[][] lines)
        {
            if (Parsed.TryGetValue(ch, out lines))
                return true;
            if (!Glyphs.TryGetValue(ch, out var src))
                return false;
            var parts = src.Split(' ');
            var list = new List<Vector2[]>();
            foreach (var part in parts)
            {
                if (part.Length < 4)
                    continue;
                var line = new Vector2[part.Length / 2];
                for (var i = 0; i < line.Length; i++)
                    line[i] = new Vector2(part[i * 2] - '0', part[i * 2 + 1] - '0');
                list.Add(line);
            }

            lines = list.ToArray();
            Parsed[ch] = lines;
            return true;
        }
    }
}
