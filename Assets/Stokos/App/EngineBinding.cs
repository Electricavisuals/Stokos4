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
        /// <summary>Clock knob range: fully left = slowest, fully right = fastest (log). PROVISIONAL (control-map §7.7).</summary>
        public const double ClockSlowest = 50.0, ClockFastest = 0.01;

        /// <summary>
        /// Probability of a sound per clock tick (loose state) at each galeta position, n/32 as if a
        /// 5-bit random word were compared with a threshold (Docs/maquina-real.md §5). PROVISIONAL:
        /// which control set it on the real machine is not known.
        /// </summary>
        public static readonly int[] TickProbability32 = { 32, 24, 20, 16, 12, 10, 8, 6, 4, 3, 2, 1 };

        /// <summary>At start-up, until a galeta is turned: 8/32, as measured in recording 03.</summary>
        public const float StartTickProbability = 8f / 32f;

        /// <summary>Odd knob: envelope relaxation, log from 10 ms (left) to 4 s (right). PROVISIONAL.</summary>
        public const double RelaxationShortest = 0.010, RelaxationLongest = 4.0;

        public static double KnobToRelaxation(float v) => RelaxationShortest * Math.Pow(RelaxationLongest / RelaxationShortest, v);

        public static float GaletaToTickProbability(float position)
        {
            int k = (((int)Math.Round(position)) % 12 + 12) % 12;
            return TickProbability32[k] / 32f;
        }

        /// <summary>
        /// Pitch model of every module, with the engine's intermodulating mixer on in 1974 mode
        /// (TEMPORARY selector at the centre of the panel, to compare).
        /// </summary>
        public PitchModel Pitch
        {
            get => (PitchModel)_engine.Module(1).Pitch;
            set
            {
                for (int m = 1; m <= StokosEngine.ModuleCount; m++) _engine.Module(m).Pitch = (int)value;
                _engine.Intermodulation = value == PitchModel.Machine1974;
            }
        }

        readonly PanelState _state;
        readonly StokosEngine _engine;
        readonly Random _random = new Random();

        public EngineBinding(PanelState state, StokosEngine engine)
        {
            _state = state;
            _engine = engine;

            // Initial state = what the panel shows (control-map §7.2 a).
            for (int i = 0; i < state.Count; i++)
                Apply(i, state[i]);
            ApplyStartupTiming();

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
                    // The galeta: probability of a sound per tick. PROVISIONAL.
                    m.TickProbability = GaletaToTickProbability(value);
                    break;
                case ControlRole.NoteTime:
                    // "Temps de relaxació de les envolupants d'amplitud" (Berenguer).
                    m.Relaxation = (float)KnobToRelaxation(value);
                    break;
                case ControlRole.ClockMultiplier:
                    // Right = slow (÷1), left = fast (÷10 on module 1, ÷20 on 2-4), as in the patch.
                    m.Divider = value >= 0.5f ? 1f : def.module == 1 ? 10f : 20f;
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

        // Start-up density: 8/32 on every module until its galeta is turned (the photo's galeta
        // positions would make module 1 three times as dense). PROVISIONAL.
        void ApplyStartupTiming()
        {
            for (int k = 1; k <= StokosEngine.ModuleCount; k++) _engine.Module(k).TickProbability = StartTickProbability;
        }

        /// <summary>
        /// BANG ("reset de seqüència"): as the patch, new random range centre (0..0.49) and width
        /// (0..0.99) for every module (the faders move to show them), and every sequence restarts
        /// with a new seed.
        /// </summary>
        void OnBang(int index)
        {
            for (int module = 1; module <= StokosEngine.ModuleCount; module++)
            {
                int c = _state.IndexOf(module, ControlRole.RangeCenter);
                int w = _state.IndexOf(module, ControlRole.RangeWidth);
                if (c >= 0) _state.Set(c, _random.Next(50) / 100f);
                if (w >= 0) _state.Set(w, _random.Next(100) / 100f);
            }
            _engine.RequestReset((uint)_random.Next() ^ (uint)DateTime.Now.Ticks);
        }
    }
}
