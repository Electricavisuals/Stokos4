using System;
using System.Globalization;
using System.Text;

namespace Stokos.Core
{
    /// <summary>Speaker layout of the output. The value is the number of speakers.</summary>
    public enum OutputMode
    {
        Mono = 1,
        Stereo = 2,
        Quad = 4,
    }

    /// <summary>
    /// Where the four module outputs (the four jacks on the back of the Stokos-4) go, and the reverb.
    /// Speakers: mono 0 = C; stereo 0 = L, 1 = R; quad 0 = front L, 1 = front R, 2 = rear L, 3 = rear R.
    /// Each layout keeps its own routing, so switching back and forth keeps the cables.
    /// Written on the main thread, read by the audio thread (benign races on ints/floats).
    /// </summary>
    public sealed class OutputSettings
    {
        public const int Modules = StokosEngine.ModuleCount;

        public volatile OutputMode Mode = OutputMode.Mono;
        public volatile ReverbType Reverb = ReverbType.Hall;
        /// <summary>Reverb amount (wet), 0..1.</summary>
        public volatile float ReverbAmount = 0f;

        readonly int[] _stereo = new int[Modules];
        readonly int[] _quad = new int[Modules];

        public OutputSettings() => ResetRoutes();

        public int SpeakerCount => (int)Mode;

        /// <summary>
        /// Default cables follow the jacks on the back (labelled 3 4 1 2 from left to right), so they
        /// do not cross: modules 3-4 on the left, 1-2 on the right; in quad the inner jacks (4, 1)
        /// go to the front speakers and the outer ones (3, 2) to the rear ones.
        /// </summary>
        public void ResetRoutes()
        {
            for (int m = 1; m <= Modules; m++)
            {
                _stereo[m - 1] = DefaultRoute(OutputMode.Stereo, m);
                _quad[m - 1] = DefaultRoute(OutputMode.Quad, m);
            }
        }

        public static int DefaultRoute(OutputMode mode, int module)
        {
            bool right = module <= 2;
            bool rear = module == 2 || module == 3;
            switch (mode)
            {
                case OutputMode.Stereo: return right ? 1 : 0;
                case OutputMode.Quad: return (rear ? 2 : 0) + (right ? 1 : 0);
                default: return 0;
            }
        }

        /// <summary>Speaker (0-based) that module 1..4 plays on, in the current layout.</summary>
        public int RouteOf(int module) => RouteOf(Mode, module);

        public int RouteOf(OutputMode mode, int module)
        {
            switch (mode)
            {
                case OutputMode.Stereo: return _stereo[module - 1];
                case OutputMode.Quad: return _quad[module - 1];
                default: return 0;
            }
        }

        /// <summary>Plugs module 1..4 into a speaker of the current layout (ignored in mono).</summary>
        public void SetRoute(int module, int speaker)
        {
            int n = SpeakerCount;
            if (n <= 1 || module < 1 || module > Modules) return;
            speaker = Math.Max(0, Math.Min(n - 1, speaker));
            if (Mode == OutputMode.Stereo) _stereo[module - 1] = speaker;
            else _quad[module - 1] = speaker;
        }

        // ---------- persistence (simple key=value text, no reflection) ----------

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append("mode=").Append((int)Mode)
              .Append(";reverb=").Append((int)Reverb)
              .Append(";amount=").Append(ReverbAmount.ToString("R", CultureInfo.InvariantCulture))
              .Append(";routes=").Append(RoutesVersion)
              .Append(";stereo=").Append(string.Join(",", _stereo))
              .Append(";quad=").Append(string.Join(",", _quad));
            return sb.ToString();
        }

        /// <summary>
        /// Version of the saved cable routes. Routes saved before the default cables followed the jacks
        /// (no version) crossed each other on the back; they are dropped for the defaults.
        /// </summary>
        const int RoutesVersion = 2;

        /// <summary>Restores what <see cref="Serialize"/> wrote; unknown or broken parts are ignored.</summary>
        public void Deserialize(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            string stereo = null, quad = null;
            int routes = 0;
            foreach (var part in text.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string key = part.Substring(0, eq), value = part.Substring(eq + 1);
                switch (key)
                {
                    case "mode":
                        if (int.TryParse(value, out int mode) && Enum.IsDefined(typeof(OutputMode), mode)) Mode = (OutputMode)mode;
                        break;
                    case "reverb":
                        if (int.TryParse(value, out int rev) && Enum.IsDefined(typeof(ReverbType), rev)) Reverb = (ReverbType)rev;
                        break;
                    case "amount":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float a))
                            ReverbAmount = Math.Max(0f, Math.Min(1f, a));
                        break;
                    case "routes": int.TryParse(value, out routes); break;
                    case "stereo": stereo = value; break;
                    case "quad": quad = value; break;
                }
            }
            if (routes < RoutesVersion) return;
            if (stereo != null) ReadRoutes(stereo, _stereo, 2);
            if (quad != null) ReadRoutes(quad, _quad, 4);
        }

        static void ReadRoutes(string value, int[] routes, int speakers)
        {
            var items = value.Split(',');
            for (int i = 0; i < routes.Length && i < items.Length; i++)
                if (int.TryParse(items[i], out int s) && s >= 0 && s < speakers) routes[i] = s;
        }
    }
}
