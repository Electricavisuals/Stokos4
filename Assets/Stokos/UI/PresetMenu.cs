using System;
using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;
using L = Stokos.UI.LineTheme;
using T = Stokos.UI.VectorTheme;

namespace Stokos.UI
{
    /// <summary>
    /// Drop-down of the "PRESET" button: four slots under the button. Tap a slot = load it and close;
    /// hold it (<see cref="HoldSeconds"/>) = save the current panel into it. A tap outside closes the menu.
    /// Styled like the current skin: help-page paper (photo), dark strip (vector), black and red (line).
    /// </summary>
    public sealed class PresetMenu : VisualElement
    {
        const float HoldSeconds = 0.7f;
        const float RowHeight = 84f;
        const float Width = 380f;
        const float Pad = 14f;

        readonly PanelPresets _presets;
        readonly VisualElement _card;
        readonly Label[] _rows = new Label[PanelPresets.SlotCount];
        readonly Label _hint;
        int _style; // 0 photo, 1 vector, 2 line

        /// <summary>Raised when the menu asks to close (slot loaded, tap outside).</summary>
        public event Action CloseRequested;

        /// <param name="anchor">Panel position of the button's bottom centre.</param>
        public PresetMenu(PanelPresets presets, Vector2Int panelSize, Vector2 anchor)
        {
            _presets = presets;
            name = "preset-menu";
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.width = panelSize.x;
            style.height = panelSize.y;
            if (ConfigView.OcrFont != null) style.unityFontDefinition = FontDefinition.FromFont(ConfigView.OcrFont);

            // Scrim: a tap anywhere outside the card closes the menu (and reaches nothing below).
            pickingMode = PickingMode.Position;
            RegisterCallback<PointerDownEvent>(e =>
            {
                e.StopPropagation();
                CloseRequested?.Invoke();
            });

            _card = new VisualElement { name = "preset-card" };
            _card.style.position = Position.Absolute;
            _card.style.width = Width;
            _card.style.left = Mathf.Max(8f, anchor.x - Width * 0.5f);
            _card.style.top = anchor.y + 10f;
            _card.style.paddingLeft = _card.style.paddingRight = Pad;
            _card.style.paddingTop = _card.style.paddingBottom = Pad;
            _card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            Add(_card);

            for (int i = 0; i < _rows.Length; i++)
            {
                var row = new Label { name = $"preset-{i + 1}" };
                row.style.height = RowHeight;
                row.style.marginBottom = i < _rows.Length - 1 ? 6 : 0;
                row.style.paddingLeft = 22;
                row.style.fontSize = 34;
                row.style.unityTextAlign = TextAnchor.MiddleLeft;
                row.style.letterSpacing = 3;
                SetRadius(row, 10f);
                int slot = i;
                Hold(row, () => Load(slot), () => Save(slot, row));
                _card.Add(row);
                _rows[i] = row;
            }

            _hint = new Label("tap: load   hold: save") { pickingMode = PickingMode.Ignore };
            _hint.style.fontSize = 20;
            _hint.style.marginTop = 12;
            _hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _card.Add(_hint);

            _presets.Changed += Refresh;
            RegisterCallback<DetachFromPanelEvent>(_ => _presets.Changed -= Refresh);
            SetSkin(false, false);
        }

        /// <summary>Photo, vector or line look.</summary>
        public void SetSkin(bool vector, bool line)
        {
            _style = line ? 2 : vector ? 1 : 0;
            Color bg = _style == 2 ? L.Backdrop : _style == 1 ? T.WithAlpha(T.Strip, 0.97f) : ConfigView.Paper;
            Color edge = _style == 2 ? L.Faint : _style == 1 ? T.PlateEdge : ConfigView.InkEdge;
            float border = _style == 1 ? 3f : 2f;
            _card.style.backgroundColor = bg;
            _card.style.borderTopWidth = _card.style.borderBottomWidth = border;
            _card.style.borderLeftWidth = _card.style.borderRightWidth = border;
            _card.style.borderTopColor = _card.style.borderBottomColor = edge;
            _card.style.borderLeftColor = _card.style.borderRightColor = edge;
            SetRadius(_card, _style == 1 ? 22f : 16f);
            _hint.style.color = _style == 2 ? T.WithAlpha(L.Cream, 0.6f) : _style == 1 ? T.Dim : ConfigView.Ink;
            Refresh();
        }

        public void Refresh()
        {
            for (int i = 0; i < _rows.Length; i++) Paint(_rows[i], i, i == _presets.Current, false);
        }

        void Paint(Label row, int slot, bool selected, bool saved)
        {
            row.text = saved ? $"{slot + 1}  SAVED" : $"{slot + 1}  {_presets.Name(slot)}";
            Color fill, text, edge;
            switch (_style)
            {
                case 2:
                    fill = selected || saved ? L.Red : Color.clear;
                    text = L.Cream;
                    edge = selected || saved ? L.Red : L.Faint;
                    break;
                case 1:
                    fill = selected || saved ? T.Cream : T.Body;
                    text = selected || saved ? T.Slot : T.Cream;
                    edge = selected || saved ? T.Cream : T.BodyEdge;
                    break;
                default:
                    fill = selected || saved ? ConfigView.HelpRed : ConfigView.Paper;
                    text = selected || saved ? ConfigView.Paper : ConfigView.Ink;
                    edge = ConfigView.InkEdge;
                    break;
            }
            row.style.backgroundColor = fill;
            row.style.color = text;
            row.style.borderTopWidth = row.style.borderBottomWidth = 2;
            row.style.borderLeftWidth = row.style.borderRightWidth = 2;
            row.style.borderTopColor = row.style.borderBottomColor = edge;
            row.style.borderLeftColor = row.style.borderRightColor = edge;
        }

        void Load(int slot)
        {
            _presets.Load(slot);
            CloseRequested?.Invoke();
        }

        void Save(int slot, Label row)
        {
            _presets.Save(slot);
            Paint(row, slot, true, saved: true);
            // Show "SAVED" for a moment, then the slot's name.
            schedule.Execute(Refresh).StartingIn(900);
        }

        /// <summary>Tap = <paramref name="tap"/> on release; held for <see cref="HoldSeconds"/> = <paramref name="hold"/> (no tap).</summary>
        void Hold(VisualElement e, Action tap, Action hold)
        {
            int pointer = -1;
            bool held = false;
            IVisualElementScheduledItem timer = null;
            e.RegisterCallback<PointerDownEvent>(ev =>
            {
                if (pointer != -1) return;
                pointer = ev.pointerId;
                held = false;
                e.CapturePointer(pointer);
                timer = e.schedule.Execute(() => { held = true; hold(); }).StartingIn((long)(HoldSeconds * 1000));
                ev.StopPropagation();
            });
            e.RegisterCallback<PointerUpEvent>(ev =>
            {
                if (ev.pointerId != pointer) return;
                timer?.Pause();
                if (e.HasPointerCapture(pointer)) e.ReleasePointer(pointer);
                pointer = -1;
                bool inside = e.ContainsPoint(ev.localPosition);
                if (!held && inside) tap();
                ev.StopPropagation();
            });
            e.RegisterCallback<PointerCaptureOutEvent>(ev =>
            {
                if (ev.pointerId != pointer) return;
                timer?.Pause();
                pointer = -1;
            });
        }

        static void SetRadius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }
    }
}
