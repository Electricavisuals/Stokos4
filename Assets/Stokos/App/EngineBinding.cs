using System;
using Stokos.Core;
using Stokos.Panel;

namespace Stokos.App
{
    /// <summary>
    /// Maps panel control values (<see cref="PanelState"/>) to engine parameters by role.
    /// This is the only place that decides what each control does to the sound
    /// (see Docs/control-map.md; provisional choices are marked PROVISIONAL).
    /// Main thread only.
    /// </summary>
    public sealed class EngineBinding : IDisposable
    {
        /// <summary>
        /// Clock knob range (x of the 50·x ms tick), log: fully left = 160 (a tick every 8 s), fully right
        /// = 4 (200 ms). The fast switch divides by <see cref="StokosModule.FastDivider"/> = 40: 200 ms to
        /// 5 ms. Together, one sound every 8 s to 200 a second, as the texts (Albert 2026-12-19).
        /// </summary>
        public const double ClockSlowest = 160.0, ClockFastest = 4.0;

        /// <summary>Odd knob: envelope relaxation, log from 10 ms (left) to 4 s (right). PROVISIONAL.</summary>
        public const double RelaxationShortest = 0.010, RelaxationLongest = 4.0;

        public static double KnobToRelaxation(float v) => RelaxationShortest * Math.Pow(RelaxationLongest / RelaxationShortest, v);

        /// <summary>Galeta position 0..11 (see <see cref="StokosModule.Galeta"/>).</summary>
        public static int GaletaPosition(float position) => (((int)Math.Round(position)) % 12 + 12) % 12;


        readonly PanelState _state;
        readonly StokosEngine _engine;
        readonly Random _random = new Random();

        public EngineBinding(PanelState state, StokosEngine engine)
        {
            _state = state;
            _engine = engine;
            _engine.Intermodulation = true; // the 1974 machine's mixer (Docs/maquina-real.md §8)

            // Initial state = what the panel shows (control-map §7.2 a).
            for (int i = 0; i < state.Count; i++)
                Apply(i, state[i]);

            state.Changed += Apply;
            state.Banged += OnBang;
        }

        public void Dispose()
        {
            _state.Changed -= Apply;
            _state.Banged -= OnBang;
        }

        public static double KnobToClock(float v) => ClockSlowest * Math.Pow(ClockFastest / ClockSlowest, v);

        void Apply(int index, float value)
        {
            var def = _state.Layout.controls[index];
            if (def.module < 1 || def.module > StokosEngine.ModuleCount) return;
            var m = _engine.Module(def.module);

            switch (def.role)
            {
                case ControlRole.BandWeight:
                    if (def.roleIndex >= 0 && def.roleIndex < StokosModule.BandCount) m.Weights[def.roleIndex] = value;
                    break;
                case ControlRole.RangeCenter:
                    m.Center = value;
                    break;
                case ControlRole.RangeWidth:
                    m.Width = value;
                    break;
                case ControlRole.ClockSpeed:
                    m.Clock = (float)KnobToClock(value);
                    break;
                case ControlRole.TimePreset:
                    // The galeta: what makes a sound (densities A-G, clocks R1-R4, previous module's notes).
                    m.Galeta = GaletaPosition(value);
                    break;
                case ControlRole.NoteTime:
                    // "Temps de relaxació de les envolupants d'amplitud" (Berenguer).
                    m.Relaxation = (float)KnobToRelaxation(value);
                    break;
                case ControlRole.ClockMultiplier:
                    // Right = slow (÷1), left = fast (÷40: the knob's 8 s - 200 ms become 200 ms - 5 ms; Albert 2026-12-19).
                    m.Divider = value >= 0.5f ? 1f : StokosModule.FastDivider;
                    break;
                case ControlRole.Waveform:
                    // PROVISIONAL (control-map §7.4): left = sine, centre = triangle, right = square.
                    m.Shape = (int)Math.Round(value);
                    break;
                case ControlRole.FollowModule1:
                    // PROVISIONAL (control-map §7.3): left = follow module 1, right = own clock.
                    m.FollowLeader = def.module != 1 && value < 0.5f;
                    break;
                case ControlRole.Mute:
                    m.Enabled = value > 0.5f;
                    break;
                // Unassigned: not connected.
            }
        }

        /// <summary>
        /// BANG ("reset de seqüència"): as the patch, new random range centre and width for every
        /// module (the faders move to show them), and every sequence restarts with a new seed. The
        /// patch drew centre 0..0.49 and width 0..0.99 of a 45-5000 Hz range; scaled by
        /// <see cref="PatchRangeScale"/> they give the same Hz in the 45-8000 Hz range.
        /// </summary>
        /// <summary>The patch's 45-5000 Hz span over the 45-8000 Hz one.</summary>
        public const float PatchRangeScale = (float)((5000.0 - 45.0) / (StokosModule.MaxFrequency - StokosModule.MinFrequency));

        void OnBang(int index)
        {
            for (int module = 1; module <= StokosEngine.ModuleCount; module++)
            {
                int c = _state.IndexOf(module, ControlRole.RangeCenter);
                int w = _state.IndexOf(module, ControlRole.RangeWidth);
                if (c >= 0) _state.Set(c, _random.Next(50) / 100f * PatchRangeScale);
                if (w >= 0) _state.Set(w, _random.Next(100) / 100f * PatchRangeScale);
            }
            _engine.RequestReset((uint)_random.Next() ^ (uint)DateTime.Now.Ticks);
        }
    }
}
