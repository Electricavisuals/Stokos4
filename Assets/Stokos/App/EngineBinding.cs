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
        /// 1974 timing: probability of a sound per clock tick at each galeta position, n/32 as if a
        /// 5-bit random word were compared with a threshold (Docs/maquina-real.md §5). PROVISIONAL:
        /// which control set it on the real machine is not known.
        /// </summary>
        public static readonly int[] TickProbability32 = { 32, 24, 20, 16, 12, 10, 8, 6, 4, 3, 2, 1 };

        /// <summary>1974 timing at start-up, until a galeta is turned: 8/32, as measured in recording 03.</summary>
        public const float StartTickProbability = 8f / 32f;

        /// <summary>Odd knob (1974 timing): envelope relaxation, log from 10 ms (left) to 4 s (right). PROVISIONAL.</summary>
        public const double RelaxationShortest = 0.010, RelaxationLongest = 4.0;

        public static double KnobToRelaxation(float v) => RelaxationShortest * Math.Pow(RelaxationLongest / RelaxationShortest, v);

        public static float GaletaToTickProbability(float position)
        {
            int k = (((int)Math.Round(position)) % 12 + 12) % 12;
            return TickProbability32[k] / 32f;
        }

        /// <summary>Timing model of every module (temporary selector at the centre of the panel).</summary>
        public TimingModel Timing
        {
            get => (TimingModel)_engine.Module(1).Timing;
            set
            {
                for (int m = 1; m <= StokosEngine.ModuleCount; m++) _engine.Module(m).Timing = (int)value;
            }
        }

        readonly PanelState _state;
        readonly StokosEngine _engine;
        readonly Random _random = new Random();
        bool _movingKnob;

        public EngineBinding(PanelState state, StokosEngine engine)
        {
            _state = state;
            _engine = engine;

            // Initial state = what the panel shows (control-map §7.2 a).
            // Presets first (they also set the clock), then every control; the clock knob wins.
            for (int i = 0; i < state.Count; i++)
                if (state.Layout.controls[i].role == ControlRole.TimePreset)
                    ApplyPreset(state.Layout.controls[i].module, state[i], moveKnob: false);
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

        public static float ClockToKnob(double clock)
        {
            if (clock <= 0) return 1f;
            double v = Math.Log(clock / ClockSlowest) / Math.Log(ClockFastest / ClockSlowest);
            return (float)(v < 0 ? 0 : v > 1 ? 1 : v);
        }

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
                    if (!_movingKnob) m.Clock = (float)KnobToClock(value);
                    break;
                case ControlRole.TimePreset:
                    // Patch timing: the patch's time preset (and clock). 1974 timing: the tick probability.
                    if (Timing == TimingModel.Machine1974) m.TickProbability = GaletaToTickProbability(value);
                    else ApplyPreset(def.module, value, moveKnob: true);
                    break;
                case ControlRole.NoteTime:
                    // 1974 timing only: "temps de relaxació de les envolupants d'amplitud" (Berenguer).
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

        // Start-up timing of module 1 (the only one on at start). Albert, 2026-12-18: the photo's galeta
        // (position 1: silences of 1000 + random(5000) ms, x5 by the clock knob = 5..30 s) made the start
        // sparse; he wants phrases of about three notes and silences of 1-3 s. With the photo's clock
        // (x ~5): notes (100 + random(140)) x5 = 0.5..1.2 s, about 3 pitches each (pitch period
        // random(500) ms); silences (200 + random(400)) x5 = 1..3 s. The clock knob still scales it;
        // turning the galeta replaces it with the patch's presets.
        const float StartSilenceMin = 200f, StartSilenceVar = 2f, StartNoteMin = 100f, StartNoteVar = 1.4f;

        void ApplyStartupTiming()
        {
            var m = _engine.Module(1);
            m.SilenceMin = StartSilenceMin;
            m.SilenceVar = StartSilenceVar;
            m.NoteMin = StartNoteMin;
            m.NoteVar = StartNoteVar;
            for (int k = 1; k <= StokosEngine.ModuleCount; k++) _engine.Module(k).TickProbability = StartTickProbability;
        }

        /// <summary>The rotary sets the time values and the clock; the clock knob turns to show it.</summary>
        void ApplyPreset(int module, float position, bool moveKnob)
        {
            var preset = TimePresets.Get(module, (int)Math.Round(position));
            var m = _engine.Module(module);
            m.SetPreset(preset);
            m.Clock = (float)preset.Clock;

            if (!moveKnob) return;
            int knob = _state.IndexOf(module, ControlRole.ClockSpeed);
            if (knob < 0) return;
            _movingKnob = true;
            try { _state.Set(knob, ClockToKnob(preset.Clock)); }
            finally { _movingKnob = false; }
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
            _engine.RequestReset((uint)_random.Next());
        }
    }
}
