namespace Stokos.Core
{
    /// <summary>
    /// The 12 time presets of each module's rotary switch ("galeta"), from stokos4.pd
    /// (see Docs/control-map.md §5). val2 of the patch is never read and is omitted.
    /// </summary>
    public readonly struct TimePreset
    {
        /// <summary>val1: module clock ("Reloj"), the time multiplier before the divider.</summary>
        public readonly double Clock;
        /// <summary>val3: minimum silence (ms before the multiplier).</summary>
        public readonly double SilenceMin;
        /// <summary>val4: minimum note (ms before the multiplier).</summary>
        public readonly double NoteMin;
        /// <summary>val5: silence variability (random extra = random(val3 * val5)).</summary>
        public readonly double SilenceVar;
        /// <summary>val6: note variability (random extra = random(val4 * val6)).</summary>
        public readonly double NoteVar;

        public TimePreset(double clock, double silenceMin, double noteMin, double silenceVar, double noteVar)
        {
            Clock = clock;
            SilenceMin = silenceMin;
            NoteMin = noteMin;
            SilenceVar = silenceVar;
            NoteVar = noteVar;
        }
    }

    public static class TimePresets
    {
        public const int Count = 12;

        static TimePreset P(double a, double b, double c, double d, double e) => new TimePreset(a, b, c, d, e);

        // Modules 1 and 2 share the same table.
        static readonly TimePreset[] M12 =
        {
            P(400, 500, 200, 9, 9),
            P(7, 1000, 100, 5, 5),
            P(8, 500, 1900, 800, 100),
            P(10, 10, 900, 2, 9),
            P(5, 10, 900, 2, 9),
            P(3, 10, 900, 2, 9),
            P(4, 10, 900, 2, 3),
            P(8, 10, 900, 2, 9),
            P(10, 10, 200, 2, 9),
            P(7, 10, 900, 2, 9),
            P(2, 10, 900, 2, 9),
            P(5, 10, 900, 2, 9),
        };

        static readonly TimePreset[] M3 =
        {
            P(1.5, 650, 250, 1000, 9),
            P(7, 1200, 100, 5, 5),
            P(2, 10, 900, 2, 9),
            P(3, 100, 200, 2, 9),
            P(32, 500, 900, 2, 9),
            P(1, 300, 900, 2, 9),
            P(12, 150, 900, 2, 9),
            P(0.1, 800, 900, 2, 9),
            P(0.1, 900, 900, 2, 9),
            P(0.1, 400, 900, 2, 9),
            P(0.1, 2000, 900, 2, 9),
            P(0.1, 1000, 900, 2, 9),
        };

        static readonly TimePreset[] M4 =
        {
            P(1.5, 650, 250, 9, 9),
            P(7, 100, 100, 5, 5),
            P(0.1, 1500, 900, 2, 9),
            P(10, 3200, 900, 2, 9),
            P(8, 10, 900, 2, 9),
            P(6, 10, 900, 2, 9),
            P(3, 10, 900, 2, 9),
            P(2.4, 10, 900, 2, 9),
            P(7, 10, 900, 2, 9),
            P(3, 10, 900, 2, 9),
            P(12, 10, 900, 2, 9),
            P(5, 10, 900, 2, 9),
        };

        /// <summary>Preset of a module (1..4) at a rotary position (wrapped to 0..11).</summary>
        public static TimePreset Get(int module, int position)
        {
            position = ((position % Count) + Count) % Count;
            switch (module)
            {
                case 3: return M3[position];
                case 4: return M4[position];
                default: return M12[position];
            }
        }
    }
}
