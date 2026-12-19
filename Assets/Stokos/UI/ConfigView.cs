using System;
using System.Collections.Generic;
using Stokos.Core;
using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;
using T = Stokos.UI.VectorTheme;

namespace Stokos.UI
{
    /// <summary>
    /// Configuration page (TOGGLE_007): the rear panel of the real machine with its four output
    /// jacks, a basic speaker layout (mono, stereo, quad) and the cables from each jack to a
    /// speaker, plus the reverb. Drag from a jack to a speaker to re-route it; tap a jack to move
    /// it to the next speaker. Laid out in panel pixels (2670x1600) like the panel.
    /// </summary>
    public sealed class ConfigView : VisualElement
    {
        /// <summary>Raised when the user changes any output setting (to save it).</summary>
        public event Action Changed;

        /// <summary>Raised when "PLAY IN BACKGROUND" is tapped, with the new state.</summary>
        public event Action<bool> PlayInBackgroundChanged;

        bool _playInBackground;
        VisualElement _backgroundButton;

        /// <summary>Keep sounding with the screen off or in another app (the app applies it).</summary>
        public bool PlayInBackground
        {
            get => _playInBackground;
            set { _playInBackground = value; if (_backgroundButton != null) Select(_backgroundButton, value); }
        }

        // Output jacks on rearPanel.png (labelled 3 4 1 2 on the real machine), by module 1..4.
        static readonly Vector2[] Jacks =
        {
            new Vector2(1259, 1127), new Vector2(1556, 1130), new Vector2(665, 1124), new Vector2(954, 1125),
        };

        // Jacks from left to right (3 4 1 2) and each module's place in that row.
        static readonly int[] JackOrder = { 3, 4, 1, 2 };
        static readonly int[] JackRank = { 2, 3, 0, 1 };

        // Cables rise through the gaps between the jack numbers (the photo's handwriting and the
        // vector labels together), panel x; the outer gaps are open to the sides.
        static readonly float[] GapLo = { float.NegativeInfinity, 709f, 1019f, 1285f, 1630f };
        static readonly float[] GapHi = { 528f, 817f, 1122f, 1419f, float.PositiveInfinity };
        const float CableGap = 24f;      // between side-by-side cables, everywhere (and plugs on a speaker)
        const float CableLane = CableGap * 0.5f; // two cables in one gap: one each side of its middle
        const float NumbersTop = 870f;   // above the numbers, the cable may turn
        const float PortraitClear = 22f; // cables keep this far from the portrait
        const float CableBend = 40f;     // the 45-degree bend from the jack into its gap (help page lines)
        const float RunBend = 16f;       // the 45-degree bends into and out of a level run
        const float CableStub = 16f;     // the last stretch, straight up into the speaker's connector
        const float CableChamfer = 9f;   // every corner is cut by this much

        // Lluís Callejo's portrait, where the listener was: between the speakers of every layout.
        static readonly Rect PortraitBox = new Rect(985, 420, 250, 380);
        // Speakers straight above the gaps the default cables rise through, so those cables go straight
        // up: L and front L above the gap between 3 and 4, R and front R between 1 and 2, the rear ones
        // beside the outer jacks. Mono above the portrait, its cables round it.
        static readonly Vector2[] MonoSpeakers = { new Vector2(1110, 215) };
        static readonly Vector2[] StereoSpeakers = { new Vector2(763, 330), new Vector2(1352, 330) };
        static readonly Vector2[] QuadSpeakers =
        {
            new Vector2(763, 230), new Vector2(1352, 230), new Vector2(470, 600), new Vector2(1700, 600),
        };
        static readonly string[] MonoNames = { "C" };
        static readonly string[] StereoNames = { "L", "R" };
        static readonly string[] QuadNames = { "FL", "FR", "RL", "RR" };

        // Photo skin: the look of the help page (help.png): paper labels with a thin dark edge and a
        // soft shadow, OCR-A lettering in black, red highlights and red lines. The paper is the cream
        // of the panel itself (median of the light pixels of hardwareclean.png), not the help's yellow.
        internal static readonly Color Paper = new Color32(221, 213, 199, 255);
        internal static readonly Color Ink = new Color32(22, 20, 15, 255);
        internal static readonly Color InkEdge = new Color32(35, 32, 25, 255);
        internal static readonly Color HelpRed = new Color32(244, 41, 39, 255);
        static readonly Color LineRed = new Color32(250, 10, 8, 255);
        const string RedTag = "<color=#F42927>";
        public const string FontResource = "Fonts/OCRA";
        static Font _ocr;

        /// <summary>OCR-A, the lettering of the help page (public domain, see UI/Fonts/OCRA-LICENSE.txt).</summary>
        public static Font OcrFont => _ocr != null ? _ocr : (_ocr = Resources.Load<Font>(FontResource));

        const float JackGrab = 85f;
        const float SpeakerDrop = 130f;
        static readonly Vector2 ConnectorOffset = new Vector2(0, 84);
        static readonly Rect CardRect = new Rect(1870, 150, 610, 900);

        // Rear panel details for the vector skin, measured on rearPanel.png (panel pixels).
        static readonly Rect RearPlate = new Rect(80, 38, 2508, 1532);
        static readonly Vector2[] RearScrews =
        {
            new Vector2(167, 54), new Vector2(2522, 54), new Vector2(146, 167), new Vector2(404, 162),
            new Vector2(620, 334), new Vector2(1175, 336), new Vector2(1493, 275), new Vector2(2075, 275),
            new Vector2(151, 548), new Vector2(410, 544), new Vector2(1488, 585), new Vector2(2075, 582),
            new Vector2(496, 679), new Vector2(199, 983), new Vector2(2054, 999), new Vector2(2415, 660),
            new Vector2(2436, 119), new Vector2(205, 1544), new Vector2(2480, 1545),
        };
        static readonly Vector2[] RearHoles =
        {
            new Vector2(1342, 56), new Vector2(1342, 1544), new Vector2(2269, 162), new Vector2(2522, 164),
            new Vector2(2395, 135), new Vector2(2269, 544), new Vector2(2519, 547), new Vector2(2372, 687),
        };
        static readonly Vector2[] DinSockets = { new Vector2(1606, 1328), new Vector2(1784, 1328) };
        static readonly Vector2 Grommet = new Vector2(1962, 1391);
        static readonly Vector2 PowerSwitch = new Vector2(2396, 1371);

        readonly OutputSettings _out;
        readonly Sprite _rear;
        readonly VisualElement _card;
        readonly List<Label> _vectorLabels = new List<Label>();
        bool _vector;
        readonly List<Label> _speakerLabels = new List<Label>();
        readonly Dictionary<OutputMode, VisualElement> _modeButtons = new Dictionary<OutputMode, VisualElement>();
        readonly Dictionary<ReverbType, VisualElement> _reverbButtons = new Dictionary<ReverbType, VisualElement>();
        readonly VisualElement _amountFill, _amountThumb;
        readonly Label _amountValue, _downmixNote;
        readonly VisualElement _amountRail;
        readonly List<Label> _texts = new List<Label>();
        readonly Label _hint;
        const float SliderWidth = 500f;

        int _dragModule;      // 1..4 while dragging a cable, else 0
        int _pointerId = -1;
        Vector2 _downPos, _dragPos;
        bool _moved;
        int _hoverSpeaker = -1;

        /// <summary>Channels of the audio device (to explain down-mixing); set by the app.</summary>
        public int DeviceChannels { get; set; } = 2;

        public ConfigView(PanelLayout layout, OutputSettings output)
        {
            _out = output;
            name = "config-view";
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.width = layout.size.x;
            style.height = layout.size.y;
            _rear = layout.rear;
            if (OcrFont != null) style.unityFontDefinition = FontDefinition.FromFont(OcrFont);
            pickingMode = PickingMode.Position;
            generateVisualContent += Draw;

            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(e => { if (e.pointerId == _pointerId) EndDrag(apply: false); });

            // ---- card ----
            // Jack numbers, written by hand on the real machine (the photo already shows them).
            for (int m = 1; m <= 4; m++)
            {
                var n = VectorLabel(m.ToString(), Jacks[m - 1] + new Vector2(-92, -104), new Vector2(100, 90), 76f);
                n.style.color = T.Accent(m);
            }
            var outs = VectorLabel("OUTPUTS", new Vector2((Jacks[2].x + Jacks[1].x) * 0.5f, Jacks[0].y + 118), new Vector2(700, 50), 30f);
            outs.style.letterSpacing = 18;
            outs.style.color = T.Dim;

            // Lluís Callejo, in pixels of light, now and then, in the middle of the speakers.
            Insert(0, new CallejoPortrait(PortraitBox));

            var card = new VisualElement { name = "config-card" };
            _card = card;
            card.style.position = Position.Absolute;
            card.style.left = CardRect.x;
            card.style.top = CardRect.y;
            card.style.width = CardRect.width;
            card.style.height = CardRect.height;
            card.style.backgroundColor = new Color(0.07f, 0.065f, 0.06f, 0.88f);
            SetRadius(card, 26f);
            card.style.paddingLeft = card.style.paddingRight = 44;
            card.style.paddingTop = 36;
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            Add(card);

            card.Add(Title("OUTPUT"));
            var modes = Row();
            foreach (var m in new[] { OutputMode.Mono, OutputMode.Stereo, OutputMode.Quad })
            {
                var mode = m;
                var b = MakeButton(m.ToString().ToUpperInvariant(), 160f, () => SetMode(mode));
                _modeButtons[m] = b;
                modes.Add(b);
            }
            card.Add(modes);
            _downmixNote = Small("");
            card.Add(_downmixNote);
            var background = Row();
            _backgroundButton = MakeButton("PLAY IN BACKGROUND", 504f, () => PlayInBackgroundChanged?.Invoke(!_playInBackground));
            background.Add(_backgroundButton);
            card.Add(background);

            card.Add(Title("REVERB"));
            var r1 = Row();
            var r2 = Row();
            foreach (ReverbType t in Enum.GetValues(typeof(ReverbType)))
            {
                var type = t;
                var b = MakeButton(t.ToString().ToUpperInvariant(), 250f, () => SetReverb(type));
                _reverbButtons[t] = b;
                ((int)t < 2 ? r1 : r2).Add(b);
            }
            card.Add(r1);
            card.Add(r2);

            var amountRow = Row();
            amountRow.style.justifyContent = Justify.SpaceBetween;
            amountRow.style.marginTop = 26;
            amountRow.Add(Small("AMOUNT"));
            _amountValue = Small("");
            amountRow.Add(_amountValue);
            card.Add(amountRow);

            var track = new VisualElement { name = "amount-track" };
            track.style.width = SliderWidth;
            track.style.height = 70;
            track.style.marginTop = 4;
            var rail = new VisualElement { pickingMode = PickingMode.Ignore };
            _amountRail = rail;
            rail.style.position = Position.Absolute;
            rail.style.left = 0;
            rail.style.top = 27;
            rail.style.width = SliderWidth;
            rail.style.height = 16;
            rail.style.backgroundColor = T.Slot;
            SetRadius(rail, 8f);
            track.Add(rail);
            _amountFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _amountFill.style.position = Position.Absolute;
            _amountFill.style.left = 0;
            _amountFill.style.top = 27;
            _amountFill.style.height = 16;
            _amountFill.style.backgroundColor = T.Cream;
            SetRadius(_amountFill, 8f);
            track.Add(_amountFill);
            _amountThumb = new VisualElement { pickingMode = PickingMode.Ignore };
            _amountThumb.style.position = Position.Absolute;
            _amountThumb.style.top = 13;
            _amountThumb.style.width = 44;
            _amountThumb.style.height = 44;
            _amountThumb.style.backgroundColor = T.Cream;
            SetRadius(_amountThumb, 22f);
            track.Add(_amountThumb);
            int sliderPointer = -1;
            track.RegisterCallback<PointerDownEvent>(e =>
            {
                sliderPointer = e.pointerId;
                track.CapturePointer(e.pointerId);
                SetAmount(e.localPosition.x / SliderWidth);
                e.StopPropagation();
            });
            track.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (e.pointerId == sliderPointer) SetAmount(e.localPosition.x / SliderWidth);
            });
            track.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.pointerId != sliderPointer) return;
                sliderPointer = -1;
                track.ReleasePointer(e.pointerId);
            });
            card.Add(track);

            var hint = Small(RedTag + "Drag</color> a jack to a speaker.\n" + RedTag + "Tap</color> a jack to move it to the next speaker.");
            hint.style.marginTop = 40;
            hint.style.whiteSpace = WhiteSpace.Normal;
            _hint = hint;
            card.Add(hint);

            SetVector(false);
            Refresh();
        }

        Label VectorLabel(string text, Vector2 centre, Vector2 size, float fontSize)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.position = Position.Absolute;
            l.style.left = centre.x - size.x * 0.5f;
            l.style.top = centre.y - size.y * 0.5f;
            l.style.width = size.x;
            l.style.height = size.y;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.fontSize = fontSize;
            Add(l);
            _vectorLabels.Add(l);
            return l;
        }

        /// <summary>Photo of the rear panel, or the rear panel drawn with Painter2D.</summary>
        public void SetVector(bool vector)
        {
            _vector = vector;
            bool photo = !vector && _rear != null;
            style.backgroundImage = photo ? new StyleBackground(_rear) : new StyleBackground(StyleKeyword.None);
            style.backgroundColor = photo ? Color.clear : T.Backdrop;
            foreach (var l in _vectorLabels) l.style.display = vector || _rear == null ? DisplayStyle.Flex : DisplayStyle.None;

            // Vector skin: dark strip colours. Photo skin: a paper label of the help page.
            _card.style.backgroundColor = vector ? T.WithAlpha(T.Strip, 0.96f) : Paper;
            float border = vector ? 3f : 2f;
            var edge = vector ? T.PlateEdge : InkEdge;
            _card.style.borderTopWidth = _card.style.borderBottomWidth = border;
            _card.style.borderLeftWidth = _card.style.borderRightWidth = border;
            _card.style.borderTopColor = _card.style.borderBottomColor = edge;
            _card.style.borderLeftColor = _card.style.borderRightColor = edge;
            SetRadius(_card, vector ? 26f : 16f);
            foreach (var l in _texts) l.style.color = vector ? T.Cream : Ink;
            _hint.style.color = vector ? T.Dim : Ink;
            _amountRail.style.backgroundColor = vector ? T.Slot : Ink;
            _amountRail.style.height = vector ? 16 : 8;
            _amountRail.style.top = vector ? 27 : 31;
            _amountFill.style.backgroundColor = vector ? T.Cream : HelpRed;
            _amountFill.style.height = vector ? 16 : 8;
            _amountFill.style.top = vector ? 27 : 31;
            _amountThumb.style.backgroundColor = vector ? T.Cream : Paper;
            float tb = vector ? 0f : 3f;
            _amountThumb.style.borderTopWidth = _amountThumb.style.borderBottomWidth = tb;
            _amountThumb.style.borderLeftWidth = _amountThumb.style.borderRightWidth = tb;
            _amountThumb.style.borderTopColor = _amountThumb.style.borderBottomColor = Ink;
            _amountThumb.style.borderLeftColor = _amountThumb.style.borderRightColor = Ink;
            Refresh();
        }

        // ---------- state ----------

        void SetMode(OutputMode mode)
        {
            _out.Mode = mode;
            Refresh();
            Changed?.Invoke();
        }

        void SetReverb(ReverbType type)
        {
            _out.Reverb = type;
            Refresh();
            Changed?.Invoke();
        }

        void SetAmount(float v)
        {
            _out.ReverbAmount = Mathf.Clamp01(v);
            RefreshAmount();
            Changed?.Invoke();
        }

        /// <summary>Updates every element from the output settings.</summary>
        public void Refresh()
        {
            foreach (var kv in _modeButtons) Select(kv.Value, kv.Key == _out.Mode);
            foreach (var kv in _reverbButtons) Select(kv.Value, kv.Key == _out.Reverb);
            Select(_backgroundButton, _playInBackground);
            RefreshAmount();

            bool downmix = _out.Mode == OutputMode.Quad && DeviceChannels < 4;
            _downmixNote.text = downmix
                ? "2 channels: quad is rendered in 3D\naround your head. Use " + RedTag + "headphones</color>."
                : "";
            _downmixNote.style.whiteSpace = WhiteSpace.Normal;
            _downmixNote.style.display = downmix ? DisplayStyle.Flex : DisplayStyle.None;

            foreach (var l in _speakerLabels) l.RemoveFromHierarchy();
            _speakerLabels.Clear();
            var pos = Speakers(_out.Mode);
            var names = Names(_out.Mode);
            for (int i = 0; i < pos.Length; i++)
            {
                var l = new Label(names[i]) { pickingMode = PickingMode.Ignore };
                l.style.position = Position.Absolute;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.fontSize = 32;
                if (_vector)
                {
                    l.style.width = 120;
                    l.style.left = pos[i].x - 60;
                    l.style.top = pos[i].y - 150;
                    l.style.color = T.Cream;
                    l.style.unityTextOutlineWidth = 1f;
                    l.style.unityTextOutlineColor = Color.black;
                }
                else
                {
                    // A small paper tag like the help page labels.
                    float w = 34 + 24 * names[i].Length;
                    l.style.width = w;
                    l.style.height = 50;
                    l.style.left = pos[i].x - w * 0.5f;
                    l.style.top = pos[i].y - 148;
                    l.style.color = Ink;
                    l.style.backgroundColor = Paper;
                    l.style.borderTopWidth = l.style.borderBottomWidth = 2;
                    l.style.borderLeftWidth = l.style.borderRightWidth = 2;
                    l.style.borderTopColor = l.style.borderBottomColor = InkEdge;
                    l.style.borderLeftColor = l.style.borderRightColor = InkEdge;
                    SetRadius(l, 9f);
                }
                Insert(0, l);
                _speakerLabels.Add(l);
            }
            MarkDirtyRepaint();
        }

        void RefreshAmount()
        {
            float a = _out.ReverbAmount;
            _amountFill.style.width = SliderWidth * a;
            _amountThumb.style.left = SliderWidth * a - 22f;
            _amountValue.text = Mathf.RoundToInt(a * 100f) + " %";
        }

        static Vector2[] Speakers(OutputMode mode) =>
            mode == OutputMode.Quad ? QuadSpeakers : mode == OutputMode.Stereo ? StereoSpeakers : MonoSpeakers;

        static string[] Names(OutputMode mode) =>
            mode == OutputMode.Quad ? QuadNames : mode == OutputMode.Stereo ? StereoNames : MonoNames;

        // ---------- cables ----------

        void OnDown(PointerDownEvent e)
        {
            if (_pointerId != -1) return;
            var p = (Vector2)e.localPosition;
            int best = 0;
            float bestD = JackGrab;
            for (int m = 1; m <= 4; m++)
            {
                float d = Vector2.Distance(p, Jacks[m - 1]);
                if (d < bestD) { bestD = d; best = m; }
            }
            if (best == 0) return;
            _pointerId = e.pointerId;
            this.CapturePointer(e.pointerId);
            _dragModule = best;
            _downPos = _dragPos = p;
            _moved = false;
            _hoverSpeaker = -1;
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != _pointerId) return;
            _dragPos = e.localPosition;
            if (!_moved && Vector2.Distance(_dragPos, _downPos) > 14f) _moved = true;
            _hoverSpeaker = NearestSpeaker(_dragPos);
            MarkDirtyRepaint();
        }

        void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != _pointerId) return;
            EndDrag(apply: true);
        }

        void EndDrag(bool apply)
        {
            int id = _pointerId;
            int module = _dragModule;
            _pointerId = -1;
            _dragModule = 0;
            if (id != -1 && this.HasPointerCapture(id)) this.ReleasePointer(id);

            if (apply && module > 0 && _out.SpeakerCount > 1)
            {
                if (!_moved)
                {
                    _out.SetRoute(module, (_out.RouteOf(module) + 1) % _out.SpeakerCount);
                    Changed?.Invoke();
                }
                else if (_hoverSpeaker >= 0)
                {
                    _out.SetRoute(module, _hoverSpeaker);
                    Changed?.Invoke();
                }
            }
            _hoverSpeaker = -1;
            MarkDirtyRepaint();
        }

        int NearestSpeaker(Vector2 p)
        {
            var pos = Speakers(_out.Mode);
            int best = -1;
            float bestD = SpeakerDrop;
            for (int i = 0; i < pos.Length; i++)
            {
                float d = Vector2.Distance(p, pos[i]);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        // ---------- drawing ----------

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var size = new Vector2(resolvedStyle.width, resolvedStyle.height);
            if (float.IsNaN(size.x)) return;

            if (_vector || _rear == null)
            {
                DrawRear(p, size);
            }
            else
            {
                // Darken the photo a little so the drawing reads well.
                p.fillColor = new Color(0f, 0f, 0f, 0.18f);
                p.BeginPath();
                p.MoveTo(Vector2.zero);
                p.LineTo(new Vector2(size.x, 0));
                p.LineTo(size);
                p.LineTo(new Vector2(0, size.y));
                p.ClosePath();
                p.Fill();
            }

            if (!_vector) DrawSoftShadow(p, CardRect, 16f);

            var speakers = Speakers(_out.Mode);
            for (int i = 0; i < speakers.Length; i++) DrawSpeaker(p, speakers[i], i == _hoverSpeaker && _dragModule > 0);

            // Cables: the plugs of the ones that share a speaker side by side, in jack order (no crossing).
            var perSpeaker = new int[speakers.Length];
            var slot = new int[5];
            foreach (int m in JackOrder)
                if (m != _dragModule) slot[m] = perSpeaker[_out.RouteOf(m)]++;
            var plug = new Vector2[5];
            var column = new float[5];
            for (int m = 1; m <= 4; m++)
            {
                if (m == _dragModule) continue;
                int s = _out.RouteOf(m);
                plug[m] = speakers[s] + ConnectorOffset + new Vector2((slot[m] - (perSpeaker[s] - 1) * 0.5f) * CableGap, 0);
                column[m] = Column(m, plug[m]);
            }
            for (int m = 1; m <= 4; m++)
            {
                if (m == _dragModule) continue;
                // Cables reaching one speaker from the same side run level one above another: the one
                // that rises further out runs higher, so they do not cross.
                int s = _out.RouteOf(m), depth = 0, count = 1;
                float side = Mathf.Sign(column[m] - speakers[s].x), far = Mathf.Abs(column[m] - speakers[s].x);
                for (int o = 1; o <= 4; o++)
                {
                    if (o == m || o == _dragModule || _out.RouteOf(o) != s || Mathf.Sign(column[o] - speakers[s].x) != side) continue;
                    count++;
                    if (Mathf.Abs(column[o] - speakers[s].x) < far) depth++;
                }
                DrawCable(p, m, plug[m], depth, count, _vector);
            }
            if (_dragModule > 0)
            {
                var end = _hoverSpeaker >= 0 ? speakers[_hoverSpeaker] + ConnectorOffset : _dragPos;
                DrawCable(p, _dragModule, end, 0, 1, _vector);
            }
            for (int m = 1; m <= 4; m++) DrawPlug(p, m, _vector);
        }

        /// <summary>The rear of the machine in the vector skin, laid out like rearPanel.png.</summary>
        static void DrawRear(Painter2D p, Vector2 size)
        {
            // Painted frame and the metal plate.
            T.FillRoundRect(p, new Rect(20, 0, size.x - 40, size.y), 28f, T.Strip);
            T.FillRoundRect(p, RearPlate, 22f, T.Plate);
            p.strokeColor = T.PlateEdge;
            p.lineWidth = 4f;
            T.RoundRect(p, RearPlate, 22f);
            p.Stroke();

            for (int i = 0; i < RearScrews.Length; i++)
            {
                var s = RearScrews[i];
                T.FillCircle(p, s, 15f, T.Body);
                var d = T.Direction(25f + i * 47f) * 9f;
                T.Line(p, s - d, s + d, T.Slot, 4f);
            }
            foreach (var h in RearHoles) T.FillCircle(p, h, 10f, T.Slot);

            // Output jacks: insulating washer, hex nut, socket. The plugs are drawn on top.
            for (int m = 1; m <= 4; m++)
            {
                var c = Jacks[m - 1];
                T.FillCircle(p, c, 62f, T.Slot);
                T.StrokeCircle(p, c, 62f, T.WithAlpha(T.Accent(m), 0.55f), 4f);
                p.fillColor = T.BodyEdge;
                p.BeginPath();
                for (int k = 0; k < 6; k++)
                {
                    var v = c + T.Direction(k * 60f) * 38f;
                    if (k == 0) p.MoveTo(v); else p.LineTo(v);
                }
                p.ClosePath();
                p.Fill();
                T.FillCircle(p, c, 22f, T.Body);
                T.FillCircle(p, c, 14f, T.Slot);
            }

            // Two DIN sockets.
            foreach (var c in DinSockets)
            {
                T.FillRoundRect(p, new Rect(c.x - 84, c.y - 42, 168, 84), 42f, T.Body);
                T.FillCircle(p, c + new Vector2(-62, 0), 6f, T.Slot);
                T.FillCircle(p, c + new Vector2(62, 0), 6f, T.Slot);
                T.FillCircle(p, c, 34f, T.Slot);
                for (int k = 0; k < 5; k++) T.FillCircle(p, c + T.Direction(-90f + k * 45f) * 20f, 4f, T.Dim);
            }

            // Spare holes, power cable through its grommet, power switch.
            T.FillCircle(p, new Vector2(1962, 1272), 30f, T.Slot);
            T.FillCircle(p, new Vector2(2054, 1272), 30f, T.Slot);
            T.FillCircle(p, new Vector2(2151, 1275), 18f, T.Slot);

            p.strokeColor = T.Cream;
            p.lineWidth = 10f;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(Grommet);
            p.BezierCurveTo(Grommet + new Vector2(30, 80), new Vector2(2080, 1520), new Vector2(2120, size.y + 20));
            p.Stroke();
            T.FillCircle(p, Grommet, 40f, T.Body);
            T.StrokeCircle(p, Grommet, 40f, T.BodyEdge, 4f);
            T.FillCircle(p, Grommet, 13f, T.Cream);

            T.FillCircle(p, PowerSwitch, 70f, T.Slot);
            T.StrokeCircle(p, PowerSwitch, 70f, T.BodyEdge, 5f);
            T.FillCircle(p, PowerSwitch, 22f, T.BodyEdge);
            T.Line(p, PowerSwitch, PowerSwitch + T.Direction(20f) * 52f, T.Cream, 20f);
        }

        /// <summary>Soft drop shadow down and to the right, like the help page labels.</summary>
        static void DrawSoftShadow(Painter2D p, Rect r, float radius)
        {
            for (int k = 6; k >= 1; k--)
            {
                float grow = k * 2.5f;
                var sr = new Rect(r.x + 7 - grow, r.y + 9 - grow, r.width + grow * 2, r.height + grow * 2);
                T.FillRoundRect(p, sr, radius + grow, new Color(0f, 0f, 0f, 0.07f));
            }
        }

        static void DrawCable(Painter2D p, int module, Vector2 end, int depth, int count, bool vector)
        {
            var colour = vector ? T.Accent(module) : LineRed;
            CablePath(module, end, depth, count, Path);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            for (int pass = 0; pass < 2; pass++)
            {
                p.strokeColor = pass == 0 ? new Color(0, 0, 0, vector ? 0.55f : 0.4f) : colour;
                p.lineWidth = pass == 0 ? (vector ? 17f : 13f) : (vector ? 10f : 7f);
                p.BeginPath();
                p.MoveTo(Path[0]);
                for (int i = 1; i < Path.Count; i++) p.LineTo(Path[i]);
                p.Stroke();
            }
            T.FillCircle(p, end, 10f, colour);
            T.StrokeCircle(p, end, 10f, vector ? new Color(0, 0, 0, 0.6f) : InkEdge, vector ? 3f : 2f);
        }

        static readonly List<Vector2> Path = new List<Vector2>(24);
        static readonly List<Vector2> Corners = new List<Vector2>(12);

        static Rect PortraitClearRect => new Rect(PortraitBox.x - PortraitClear, PortraitBox.y - PortraitClear,
            PortraitBox.width + 2f * PortraitClear, PortraitBox.height + 2f * PortraitClear);

        /// <summary>
        /// x where a cable from <paramref name="module"/>'s jack to <paramref name="plug"/> rises: in the gap
        /// between the numbers on the plug's side (the other side if that gap is under the portrait and the
        /// plug above its bottom); right under the plug if it is over the gap, so the cable goes straight up.
        /// </summary>
        public static float Column(int module, Vector2 plug)
        {
            int rank = JackRank[module - 1];
            var start = Jacks[module - 1];
            var clear = PortraitClearRect;
            bool left = plug.x < start.x;
            int gap = left ? rank : rank + 1;
            if (plug.y < clear.yMax && GapLo[gap] < clear.xMax && GapHi[gap] > clear.xMin)
            {
                left = !left;
                gap = left ? rank : rank + 1;
            }
            float lo = GapLo[gap] + CableLane, hi = GapHi[gap] - CableLane;
            if (plug.x >= lo && plug.x <= hi) return plug.x;
            if (float.IsNegativeInfinity(GapLo[gap])) return hi;
            if (float.IsPositiveInfinity(GapHi[gap])) return lo;
            return (GapLo[gap] + GapHi[gap]) * 0.5f + (left ? CableLane : -CableLane);
        }

        /// <summary>
        /// A cable drawn like the lines of the help page: straight stretches, 45-degree bends and small
        /// chamfers at every corner. It leaves the jack sideways, rises through its gap (<see cref="Column"/>),
        /// and if the plug is not right above, runs level just under the speaker (under the portrait if the
        /// run would cross it) and enters the connector from below. <paramref name="depth"/> of
        /// <paramref name="count"/>: its place among the cables reaching the speaker from the same side.
        /// </summary>
        public static void CablePath(int module, Vector2 end, int depth, int count, List<Vector2> path)
        {
            var start = Jacks[module - 1];
            float gx = Column(module, end);
            Corners.Clear();
            Corners.Add(start);
            float dx = gx - start.x, d = Mathf.Min(CableBend, Mathf.Abs(dx));
            if (Mathf.Abs(dx) > d) Corners.Add(new Vector2(gx - Mathf.Sign(dx) * d, start.y));
            Corners.Add(new Vector2(gx, start.y - d));

            float run = end.y + CableStub + RunBend + CableGap * (count - 1 - depth);
            if (Mathf.Abs(end.x - gx) < 0.5f || run >= NumbersTop - CableLane)
            {
                if (Mathf.Abs(end.x - gx) >= 0.5f) Corners.Add(new Vector2(gx, NumbersTop)); // dragged low
                Corners.Add(end);
                Chamfer(Corners, path);
                return;
            }
            var clear = PortraitClearRect;
            float x0 = Mathf.Min(gx, end.x), x1 = Mathf.Max(gx, end.x);
            if (x0 < clear.xMax && x1 > clear.xMin && run + RunBend > clear.yMin && run - RunBend < clear.yMax)
                run = NumbersTop - CableLane - CableGap * depth; // under the portrait
            float side = Mathf.Sign(end.x - gx), k = Mathf.Min(RunBend, Mathf.Abs(end.x - gx) * 0.5f);
            Corners.Add(new Vector2(gx, run + k));
            Corners.Add(new Vector2(gx + side * k, run));
            Corners.Add(new Vector2(end.x - side * k, run));
            Corners.Add(new Vector2(end.x, run - k));
            Corners.Add(end);
            Chamfer(Corners, path);
        }

        /// <summary>The polyline with each corner cut by <see cref="CableChamfer"/> (less on short stretches).</summary>
        static void Chamfer(List<Vector2> corners, List<Vector2> path)
        {
            path.Clear();
            path.Add(corners[0]);
            for (int i = 1; i < corners.Count - 1; i++)
            {
                Vector2 a = corners[i - 1], b = corners[i], c = corners[i + 1];
                Vector2 u = a - b, v = c - b;
                float lu = u.magnitude, lv = v.magnitude;
                if (lu < 0.01f || lv < 0.01f) continue;
                if (Mathf.Abs(u.x * v.y - u.y * v.x) < 0.01f * lu * lv) { path.Add(b); continue; } // straight on
                path.Add(b + u / lu * Mathf.Min(CableChamfer, lu * 0.45f));
                path.Add(b + v / lv * Mathf.Min(CableChamfer, lv * 0.45f));
            }
            path.Add(corners[corners.Count - 1]);
        }

        static void DrawPlug(Painter2D p, int module, bool vector)
        {
            var c = Jacks[module - 1];
            T.FillCircle(p, c, 30f, new Color(0, 0, 0, 0.5f));
            T.FillCircle(p, c, 24f, vector ? T.Accent(module) : LineRed);
            if (!vector) T.StrokeCircle(p, c, 24f, InkEdge, 2f);
            T.FillCircle(p, c, 11f, T.Slot);
        }

        static void DrawSpeaker(Painter2D p, Vector2 c, bool hover)
        {
            var body = new Rect(c.x - 62, c.y - 84, 124, 168);
            T.FillRoundRect(p, new Rect(body.x + 6, body.y + 8, body.width, body.height), 16f, new Color(0, 0, 0, 0.45f));
            T.FillRoundRect(p, body, 16f, new Color32(34, 32, 30, 255));
            p.strokeColor = hover ? T.Cream : new Color32(96, 90, 84, 255);
            p.lineWidth = hover ? 6f : 3f;
            T.RoundRect(p, body, 16f);
            p.Stroke();
            var woofer = c + new Vector2(0, 26);
            T.FillCircle(p, woofer, 42f, T.Slot);
            T.StrokeCircle(p, woofer, 42f, new Color32(120, 112, 102, 255), 4f);
            T.FillCircle(p, woofer, 15f, new Color32(72, 68, 62, 255));
            var tweeter = c + new Vector2(0, -50);
            T.FillCircle(p, tweeter, 16f, T.Slot);
            T.StrokeCircle(p, tweeter, 16f, new Color32(120, 112, 102, 255), 3f);
            T.FillCircle(p, c + ConnectorOffset, 9f, new Color32(150, 142, 130, 255));
        }

        // ---------- small UI helpers ----------

        static void SetRadius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }

        Label Title(string text)
        {
            var l = new Label(text);
            l.style.fontSize = 36;
            l.style.letterSpacing = 4;
            l.style.marginTop = 22;
            l.style.marginBottom = 12;
            _texts.Add(l);
            return l;
        }

        Label Small(string text)
        {
            var l = new Label(text);
            l.style.fontSize = 25;
            _texts.Add(l);
            return l;
        }

        static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.marginBottom = 12;
            return r;
        }

        static VisualElement MakeButton(string text, float width, Action onClick)
        {
            var b = new VisualElement();
            b.style.width = width;
            b.style.height = 78;
            b.style.marginRight = 12;
            b.style.justifyContent = Justify.Center;
            b.style.alignItems = Align.Center;
            SetRadius(b, 10f);
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 2;
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = 27;
            l.style.letterSpacing = 1;
            b.Add(l);
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                onClick();
                e.StopPropagation();
            });
            return b;
        }

        void Select(VisualElement button, bool selected)
        {
            Color bg, edge, text;
            if (_vector)
            {
                bg = selected ? T.Cream : T.Body;
                edge = selected ? T.Cream : T.BodyEdge;
                text = selected ? T.Slot : T.Cream;
            }
            else
            {
                // Help page look: paper with an ink outline; the chosen one in the help red.
                bg = selected ? HelpRed : Paper;
                edge = InkEdge;
                text = selected ? Paper : Ink;
            }
            button.style.backgroundColor = bg;
            button.style.borderTopColor = button.style.borderBottomColor = edge;
            button.style.borderLeftColor = button.style.borderRightColor = edge;
            var l = button.Q<Label>();
            if (l != null) l.style.color = text;
        }
    }
}
