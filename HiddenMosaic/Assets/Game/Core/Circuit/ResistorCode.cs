using System;
using System.Collections.Generic;

namespace Game.Core.Circuit
{
    /// <summary>Standard resistor band colours (digit value = enum value for Black..White).</summary>
    public enum BandColor
    {
        Black = 0,
        Brown = 1,
        Red = 2,
        Orange = 3,
        Yellow = 4,
        Green = 5,
        Blue = 6,
        Violet = 7,
        Grey = 8,
        White = 9,
        Gold = 10,
        Silver = 11
    }

    /// <summary>
    /// Resistor colour code: digits, multiplier, tolerance. Values are whole ohms (min 10 Ω for 4-band,
    /// 100 Ω for 5-band) on the E12 series, which is what the generator uses.
    /// </summary>
    public static class ResistorCode
    {
        /// <summary>E12 mantissas ×10 (10 = 1.0, 47 = 4.7).</summary>
        public static readonly int[] E12 = { 10, 12, 15, 18, 22, 27, 33, 39, 47, 56, 68, 82 };

        /// <summary>
        /// 4 bands: digit, digit, multiplier, gold. 5 bands: digit ×3, multiplier, brown (1%).
        /// Throws if the value cannot be written with that many significant digits.
        /// </summary>
        public static BandColor[] Encode(long ohms, int bands = 4)
        {
            if (bands != 4 && bands != 5)
                throw new ArgumentOutOfRangeException(nameof(bands));
            var digits = bands - 2;
            var min = Pow10(digits - 1);
            if (ohms < min)
                throw new ArgumentOutOfRangeException(nameof(ohms), "Too small for " + bands + " bands.");

            var exponent = 0;
            var mantissa = ohms;
            while (mantissa >= Pow10(digits))
            {
                if (mantissa % 10 != 0)
                    throw new ArgumentException("Too many significant digits: " + ohms);
                mantissa /= 10;
                exponent++;
            }

            if (exponent > 9)
                throw new ArgumentOutOfRangeException(nameof(ohms));

            var result = new BandColor[bands];
            for (var i = digits - 1; i >= 0; i--)
            {
                result[i] = (BandColor)(mantissa % 10);
                mantissa /= 10;
            }

            result[digits] = (BandColor)exponent;
            result[bands - 1] = bands == 4 ? BandColor.Gold : BandColor.Brown;
            return result;
        }

        public static long Decode(IReadOnlyList<BandColor> bands)
        {
            if (bands == null || (bands.Count != 4 && bands.Count != 5))
                throw new ArgumentException("Expected 4 or 5 bands.");
            var digits = bands.Count - 2;
            long value = 0;
            for (var i = 0; i < digits; i++)
            {
                var d = (int)bands[i];
                if (d > 9)
                    throw new ArgumentException("Digit band cannot be " + bands[i]);
                value = value * 10 + d;
            }

            var mult = (int)bands[digits];
            if (mult > 9)
                throw new ArgumentException("Multiplier band " + bands[digits] + " not supported.");
            return value * Pow10(mult);
        }

        /// <summary>Silkscreen style: 470, 4.7k, 47k, 1M, 2.2M.</summary>
        public static string Format(long ohms)
        {
            if (ohms >= 1_000_000)
                return Trim(ohms / 1_000_000.0) + "M";
            if (ohms >= 1_000)
                return Trim(ohms / 1_000.0) + "k";
            return ohms.ToString();
        }

        /// <summary>Random E12 value in [minOhms, maxOhms].</summary>
        public static long RandomE12(Random rng, long minOhms = 100, long maxOhms = 1_000_000)
        {
            var pool = new List<long>();
            for (var exp = 0; exp <= 6; exp++)
            {
                foreach (var m in E12)
                {
                    var v = m * Pow10(exp);
                    if (v >= minOhms && v <= maxOhms)
                        pool.Add(v);
                }
            }

            return pool[rng.Next(pool.Count)];
        }

        /// <summary>
        /// Plausible wrong values a player could confuse with <paramref name="ohms"/>: wrong multiplier
        /// (×10, ÷10) and a neighbouring E12 mantissa (one digit band off). Distinct, never the input.
        /// </summary>
        public static List<long> NearMisses(long ohms, int count, Random rng)
        {
            var candidates = new List<long>();
            void Add(long v)
            {
                if (v >= 10 && v <= 10_000_000 && v != ohms && !candidates.Contains(v))
                    candidates.Add(v);
            }

            Add(ohms * 10);
            Add(ohms / 10);
            var exp = 0;
            var m = ohms;
            while (m >= 100)
            {
                m /= 10;
                exp++;
            }

            var idx = Array.IndexOf(E12, (int)m);
            if (idx >= 0)
            {
                Add(E12[(idx + 1) % E12.Length] * Pow10(exp + (idx + 1 >= E12.Length ? 1 : 0)));
                Add(E12[(idx + E12.Length - 1) % E12.Length] * Pow10(exp - (idx == 0 ? 1 : 0)));
                Add(E12[(idx + 2) % E12.Length] * Pow10(exp + (idx + 2 >= E12.Length ? 1 : 0)));
            }

            Add(ohms * 100);
            Shuffle(candidates, rng);
            if (candidates.Count > count)
                candidates.RemoveRange(count, candidates.Count - count);
            return candidates;
        }

        public static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static string Trim(double v)
        {
            return v.ToString(v % 1 == 0 ? "0" : "0.#", System.Globalization.CultureInfo.InvariantCulture);
        }

        static long Pow10(int e)
        {
            if (e < 0)
                return 0;
            long v = 1;
            for (var i = 0; i < e; i++)
                v *= 10;
            return v;
        }
    }
}
