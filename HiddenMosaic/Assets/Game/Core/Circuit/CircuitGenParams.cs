using System;

namespace Game.Core.Circuit
{
    /// <summary>
    /// Knobs for one generated board. Density comes from the grid size (more nodes = smaller parts on
    /// screen) and the decorative counts; difficulty from the fault counts.
    /// </summary>
    [Serializable]
    public sealed class CircuitGenParams
    {
        public int Seed = 1;

        /// <summary>Grid nodes across / down. Portrait boards suit phones.</summary>
        public int Width = 30;
        public int Height = 46;

        /// <summary>Powered branches: branch 0 drives the bulb, the others an LED each.</summary>
        public int Branches = 2;
        /// <summary>Extra series parts per branch (resistor / diode / inductor) besides the limiter and load.</summary>
        public int ExtraSeriesMin;
        public int ExtraSeriesMax = 1;
        /// <summary>Electrolytic caps across the rails.</summary>
        public int DecouplingCaps = 1;

        // Decor (density)
        public int Ics;
        public int PassivesPerIc = 3;
        public int BusLinesPerIc = 2;
        public int Crystals;
        public int Transistors;
        public int SmdFill;
        public int StitchVias;
        public int TestPoints;

        // Faults
        public int TraceGaps = 1;
        public int ColdJoints;
        public int WrongResistors = 1;
        public int ReversedParts;
        public int BurntCaps;

        public int FaultCount => TraceGaps + ColdJoints + WrongResistors + ReversedParts + BurntCaps;

        public CircuitGenParams Clone() => (CircuitGenParams)MemberwiseClone();
    }

}
