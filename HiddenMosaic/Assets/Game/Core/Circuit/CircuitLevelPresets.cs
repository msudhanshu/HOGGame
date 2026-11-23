namespace Game.Core.Circuit
{
    /// <summary>
    /// Default difficulty curve: bigger grids (smaller parts on screen) and more decor make the board
    /// denser; fault counts and kinds ramp up. Used to seed the level set asset and by tests.
    /// </summary>
    public static class CircuitLevelPresets
    {
        public const int Count = 6;

        /// <summary>Wave settings per level (waveSize 0 = free-for-all). Targets = size * count; faults beyond that are unlisted extras.</summary>
        public static void Waves(int level, out int waveSize, out int waveCount)
        {
            switch (level)
            {
                case 0:
                case 1: waveSize = 0; waveCount = 0; break;
                case 2: waveSize = 2; waveCount = 2; break;
                case 3: waveSize = 2; waveCount = 2; break;
                case 4: waveSize = 2; waveCount = 3; break;
                default: waveSize = 3; waveCount = 2; break;
            }
        }

        public static CircuitGenParams Get(int level, int seed)
        {
            var p = new CircuitGenParams { Seed = seed };
            switch (level)
            {
                case 0: // first board: big parts, one gap + one wrong resistor
                    p.Width = 22; p.Height = 34; p.Branches = 1; p.ExtraSeriesMin = 0; p.ExtraSeriesMax = 1;
                    p.DecouplingCaps = 1; p.Ics = 0; p.SmdFill = 2; p.StitchVias = 4; p.TestPoints = 0;
                    p.TraceGaps = 1; p.WrongResistors = 1;
                    break;
                case 1:
                    p.Width = 28; p.Height = 44; p.Branches = 2; p.ExtraSeriesMax = 1;
                    p.Ics = 1; p.PassivesPerIc = 3; p.SmdFill = 4; p.StitchVias = 8; p.TestPoints = 1;
                    p.TraceGaps = 1; p.WrongResistors = 1; p.ReversedParts = 1;
                    break;
                case 2:
                    p.Width = 34; p.Height = 54; p.Branches = 2; p.ExtraSeriesMin = 1; p.ExtraSeriesMax = 2;
                    p.Ics = 2; p.PassivesPerIc = 4; p.BusLinesPerIc = 3; p.Crystals = 1; p.Transistors = 1;
                    p.SmdFill = 6; p.StitchVias = 12; p.TestPoints = 2;
                    p.TraceGaps = 2; p.ColdJoints = 1; p.WrongResistors = 1; p.ReversedParts = 1;
                    break;
                case 3:
                    p.Width = 42; p.Height = 66; p.Branches = 3; p.ExtraSeriesMin = 1; p.ExtraSeriesMax = 2;
                    p.DecouplingCaps = 2; p.Ics = 3; p.PassivesPerIc = 5; p.BusLinesPerIc = 4; p.Crystals = 1;
                    p.Transistors = 2; p.SmdFill = 10; p.StitchVias = 20; p.TestPoints = 3;
                    p.TraceGaps = 2; p.ColdJoints = 1; p.WrongResistors = 1; p.ReversedParts = 1; p.BurntCaps = 1;
                    break;
                case 4:
                    p.Width = 52; p.Height = 80; p.Branches = 3; p.ExtraSeriesMin = 1; p.ExtraSeriesMax = 3;
                    p.DecouplingCaps = 2; p.Ics = 5; p.PassivesPerIc = 6; p.BusLinesPerIc = 5; p.Crystals = 2;
                    p.Transistors = 4; p.SmdFill = 18; p.StitchVias = 30; p.TestPoints = 4;
                    p.TraceGaps = 2; p.ColdJoints = 1; p.WrongResistors = 2; p.ReversedParts = 1; p.BurntCaps = 1;
                    break;
                default: // motherboard: tiny parts, everything needs the lens
                    p.Width = 64; p.Height = 100; p.Branches = 4; p.ExtraSeriesMin = 1; p.ExtraSeriesMax = 3;
                    p.DecouplingCaps = 3; p.Ics = 8; p.PassivesPerIc = 7; p.BusLinesPerIc = 6; p.Crystals = 3;
                    p.Transistors = 6; p.SmdFill = 30; p.StitchVias = 50; p.TestPoints = 5;
                    p.TraceGaps = 2; p.ColdJoints = 2; p.WrongResistors = 2; p.ReversedParts = 1; p.BurntCaps = 1;
                    break;
            }

            return p;
        }
    }
}
