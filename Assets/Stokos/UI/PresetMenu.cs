using System;
using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;
using L = Stokos.UI.LineTheme;
using T = Stokos.UI.VectorTheme;

namespace Stokos.UI
{
    /// <summary>
    /// Drop-down of the "PRESET" button, under the button: a module selector (1-4) and four module
    /// preset slots. Tap a slot = load it into the chosen module and close; hold it
    /// (<see cref="HoldSeconds"/>) = save the chosen module into it. A tap outside closes the menu.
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
        readonly Label[] _modules = new Label[PanelPresets.ModuleCount];
        readonly Label _hint;
        int _style; // 0 photo, 1 vector, 2 line
        int _module = 1;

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

            // Module selector: which module the slots load into and save from.
            var tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.marginBottom = 12;
            for (int m = 0; m < _modules.Length; m++)
            {
                var tab = new Label((m + 1).ToString()) { name = $"preset-module-{m + 1}" };
                tab.style.flexGrow = 1;
                tab.style.height = 70;
                tab.style.marginRight = m < _modules.Length - 1 ? 8 : 0;
                tab.style.fontSize = 36;
                tab.style.unityTextAlign = TextAnchor.MiddleCenter;
                SetRadius(tab, 10f);
                int module = m + 1;
                tab.RegisterCallback<PointerDownEvent>(e =>
                {
                    _module = module;
                    Refresh();
                    e.StopPropagation();
                });
                tabs.Add(tab);
                _modules[m] = tab;
            }
            _card.Add(tabs);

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

            _hint = new Label { pickingMode = PickingMode.Ignore };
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
            for (int m = 0; m < _modules.Length; m++) PaintBox(_modules[m], m + 1 == _module);
            for (int i = 0; i < _rows.Length; i++) Paint(_rows[i], i, i == _presets.Current(_module), false);
            _hint.text = $"tap: load into {_module}   hold: save {_module}";
        }

        void Paint(Label row, int slot, bool selected, bool saved)
        {
            row.text = saved ? $"{slot + 1}  SAVED" : $"{slot + 1}  {_presets.Name(slot)}";
            PaintBox(row, selected || saved);
        }

        /// <summary>Colours a row or a module tab: highlighted or plain, in the current style.</summary>
        void PaintBox(Label row, bool on)
        {
            Color fill, text, edge;
            switch (_style)
            {
                case 2:
                    fill = on ? L.Red : Color.clear;
                    text = L.Cream;
                    edge = on ? L.Red : L.Faint;
                    break;
                case 1:
                    fill = on ? T.Cream : T.Body;
                    text = on ? T.Slot : T.Cream;
                    edge = on ? T.Cream : T.BodyEdge;
                    break;
                default:
                    fill = on ? ConfigView.HelpRed : ConfigView.Paper;
                    text = on ? ConfigView.Paper : ConfigView.Ink;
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
            _presets.Load(slot, _module);
            CloseRequested?.Invoke();
        }

        void Save(int slot, Label row)
        {
            _presets.Save(slot, _module);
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
