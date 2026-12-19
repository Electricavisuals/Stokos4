using System;
using System.Globalization;
using System.IO;
using System.Text;
using Stokos.App;
using Stokos.Core;
using Stokos.Panel;
using UnityEditor;

public static class PitchSim
{
    const int Rate = 48000;

    public static string Run(string outDir, double seconds, string tag)
    {
        var layout = AssetDatabase.LoadAssetAtPath<PanelLayout>("Assets/Stokos/Data/Resources/CONTROLS.csv");
        var inv = CultureInfo.InvariantCulture;
        var info = new StringBuilder();
        foreach (int module in new[] { 1, 3 })
        {
            var engine = new StokosEngine(Rate, 20261219u);
            var state = new PanelState(layout);
            var binding = new EngineBinding(state, engine);
            var m = engine.Module(module);
            m.FollowLeader = false;
            m.Pitch = (int)PitchModel.Machine1974;

            double span = StokosModule.MaxFrequency - StokosModule.MinFrequency;
            double fc = StokosModule.MinFrequency + Math.Max(0, Math.Min(1, m.Center)) * span;
            double hw = Math.Max(0, Math.Min(1, m.Width)) * span * 0.5;
            double hi = Math.Min(StokosModule.MaxFrequency, Math.Max(StokosModule.MinFrequency, fc + hw));
            double lo = Math.Min(StokosModule.MaxFrequency, Math.Max(StokosModule.MinFrequency, fc - hw));
            var w = new double[StokosModule.BandCount];
            double sumW = 0;
            for (int i = 0; i < w.Length; i++) { w[i] = Math.Max(0f, m.Weights[i]); sumW += w[i]; }

            // Real machine prototype: 20-bit LFSR (taps 20, 17: maximal), one step per sound,
            // bits 0..9 -> faders A..K (band 0..9), V = sum fader*bit, f = lo + V/sum * (hi - lo).
            uint reg = 0b11011_11100_10000_01111u ^ ((uint)module * 0x9E37u & 0xFFFFFu);
            if (reg == 0) reg = 1;

            var sb = new StringBuilder("t,app,real,env\n");
            long total = (long)(seconds * Rate);
            for (long n = 0; n < total; n++)
            {
                float env = m.Envelope;
                m.Step(null);
                if (!m.PitchTicked) continue;
                uint fb = ((reg >> 19) ^ (reg >> 16)) & 1u;
                reg = ((reg << 1) | fb) & 0xFFFFFu;
                double v = 0;
                for (int i = 0; i < 10; i++) if (((reg >> i) & 1u) != 0) v += w[i];
                double real = sumW > 0 ? lo + v / sumW * (hi - lo) : lo;
                sb.Append((n / (double)Rate).ToString("0.0000", inv)).Append(',')
                  .Append(m.Frequency.ToString("0.00", inv)).Append(',')
                  .Append(real.ToString("0.00", inv)).Append(',')
                  .Append(env.ToString("0.000", inv)).Append('\n');
            }
            File.WriteAllText(Path.Combine(outDir, $"events_{tag}_m{module}.csv"), sb.ToString());
            info.Append($"m{module};lo={lo.ToString("0.0", inv)};hi={hi.ToString("0.0", inv)};relax={m.Relaxation.ToString("0.000", inv)};p={m.TickProbability.ToString("0.000", inv)};clock={m.Clock.ToString("0.000", inv)};div={m.Divider.ToString(inv)};sing={m.Singularity.ToString(inv)};per={m.Periodicity.ToString(inv)};w={string.Join("|", Array.ConvertAll(w, x => x.ToString("0.00", inv)))}\n");
            binding.Dispose();
        }
        File.WriteAllText(Path.Combine(outDir, tag + "_info.txt"), info.ToString());
        return info.ToString();
    }
}
