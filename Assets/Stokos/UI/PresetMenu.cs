using System;
using System.Collections.Generic;
using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;
using L = Stokos.UI.LineTheme;
using T = Stokos.UI.VectorTheme;

namespace Stokos.UI
{
    /// <summary>
    /// Drop-down of the "P" button, under the button: a module selector (1-4), the preset list
    /// (factory presets, then the user's) and "+ SAVE".
    /// - Tap a preset = load it into the chosen module and close.
    /// - "+ SAVE" = save the chosen module as a new user preset (never over a factory one).
    /// - Hold a user preset (<see cref="HoldSeconds"/>) = rename or delete it.
    /// - Drag the list up and down (or the mouse wheel) when it is longer than <see cref="VisibleRows"/>.
    /// - A tap outside closes the menu.
    /// Styled like the current skin: panel cream paper (photo), dark strip (vector), black and red (line).
    /// </summary>
    public sealed class PresetMenu : VisualElement
    {
        const float HoldSeconds = 0.7f;
        const float RowHeight = 78f;
        const float RowGap = 6f;
        const float Width = 420f;
        const float Pad = 14f;
        const int VisibleRows = 8;
        /// <summary>Panel pixels a finger must move before a press becomes a scroll.</summary>
        const float ScrollSlop = 14f;

        readonly PanelPresets _presets;
        readonly VisualElement _card;
        readonly Label[] _modules = new Label[PanelPresets.ModuleCount];
        readonly VisualElement _viewport, _content;
        readonly List<Label> _rows = new List<Label>();
        readonly Label _save;
        readonly Label _hint;
        readonly VisualElement _editor;
        readonly TextField _nameField;
        readonly Label _editTitle;
        readonly List<Label> _editButtons = new List<Label>();
        readonly Label _deleteButton;
        const int SavingNew = -2; // _editing while naming a new preset
        int _style; // 0 photo, 1 vector, 2 line
        int _module = 1;
        float _scroll;
        int _editing = -1;
        int _flash = -1;

        /// <summary>Raised when the menu asks to close (preset loaded, tap outside).</summary>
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

            // Module selector: which module the presets load into and save from.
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

            // The list: a clipped viewport with the rows in a content element moved by the scroll.
            _viewport = new VisualElement { name = "preset-list" };
            _viewport.style.overflow = Overflow.Hidden;
            _viewport.RegisterCallback<WheelEvent>(e =>
            {
                SetScroll(_scroll + e.delta.y * 40f);
                e.StopPropagation();
            });
            _content = new VisualElement();
            _content.style.position = Position.Absolute;
            _content.style.left = 0;
            _content.style.right = 0;
            _viewport.Add(_content);
            _card.Add(_viewport);

            _save = NewRow("preset-save");
            _save.style.marginTop = 12;
            _save.style.unityTextAlign = TextAnchor.MiddleCenter;
            _save.RegisterCallback<PointerDownEvent>(e =>
            {
                e.StopPropagation();
                OpenSaveEditor(); // always ask for a name (Albert, 2026-12-19)
            });
            _card.Add(_save);

            _hint = new Label { pickingMode = PickingMode.Ignore };
            _hint.style.fontSize = 19;
            _hint.style.marginTop = 12;
            _hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _hint.style.whiteSpace = WhiteSpace.Normal;
            _card.Add(_hint);

            // Rename / delete editor, shown in place of the list.
            _editor = new VisualElement { name = "preset-editor" };
            _editor.style.display = DisplayStyle.None;
            _editTitle = new Label();
            _editTitle.style.fontSize = 22;
            _editTitle.style.marginBottom = 10;
            _editor.Add(_editTitle);
            _nameField = new TextField { maxLength = PanelPresets.MaxNameLength, name = "preset-name" };
            _nameField.style.fontSize = 34;
            _nameField.style.height = 70;
            _nameField.style.marginBottom = 12;
            _nameField.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) ConfirmRename();
            });
            _editor.Add(_nameField);
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.Add(EditButton("OK", ConfirmRename, 0));
            _deleteButton = EditButton("DELETE", ConfirmDelete, 8);
            buttons.Add(_deleteButton);
            buttons.Add(EditButton("CANCEL", CloseEditor, 8));
            _editor.Add(buttons);
            _card.Add(_editor);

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
            Color ink = _style == 2 ? T.WithAlpha(L.Cream, 0.6f) : _style == 1 ? T.Dim : ConfigView.Ink;
            _hint.style.color = ink;
            _editTitle.style.color = ink;
            Refresh();
        }

        /// <summary>Makes a module (1..4) the one presets load into and save from.</summary>
        public void SelectModule(int module)
        {
            if (module < 1 || module > _modules.Length || module == _module) return;
            _module = module;
            Refresh();
        }

        public void Refresh()
        {
            for (int m = 0; m < _modules.Length; m++) PaintBox(_modules[m], m + 1 == _module);

            int count = _presets.Count;
            while (_rows.Count < count) _rows.Add(NewPresetRow(_rows.Count));
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                row.style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
                if (i >= count) continue;
                row.style.top = i * (RowHeight + RowGap);
                bool saved = i == _flash;
                row.text = saved ? "SAVED" : _presets.Name(i);
                PaintBox(row, saved || i == _presets.Current(_module));
            }
            int visible = Mathf.Min(count, VisibleRows);
            _viewport.style.height = Mathf.Max(0f, visible * (RowHeight + RowGap) - RowGap);
            _content.style.height = count * (RowHeight + RowGap);
            SetScroll(_scroll);

            _save.text = $"+ SAVE {_module}";
            PaintBox(_save, false);
            _hint.text = $"tap: load into {_module}\nhold a user preset: rename";
            foreach (var b in _editButtons) PaintBox(b, false);
            PaintField();
        }

        Label NewRow(string rowName)
        {
            var row = new Label { name = rowName };
            row.style.height = RowHeight;
            row.style.paddingLeft = 22;
            row.style.fontSize = 32;
            row.style.unityTextAlign = TextAnchor.MiddleLeft;
            row.style.letterSpacing = 3;
            SetRadius(row, 10f);
            return row;
        }

        Label NewPresetRow(int index)
        {
            var row = NewRow($"preset-{index + 1}");
            row.style.position = Position.Absolute;
            row.style.left = 0;
            row.style.right = 0;
            RowGestures(row, index);
            _content.Add(row);
            return row;
        }

        float MaxScroll => Mathf.Max(0f, _presets.Count * (RowHeight + RowGap) - RowGap - VisibleRows * (RowHeight + RowGap) + RowGap);

        void SetScroll(float value)
        {
            _scroll = Mathf.Clamp(value, 0f, MaxScroll);
            _content.style.top = -_scroll;
        }

        void ScrollToEnd() => SetScroll(float.MaxValue);

        /// <summary>
        /// A row's touch: tap = load; held still for <see cref="HoldSeconds"/> = rename (user presets);
        /// moved more than <see cref="ScrollSlop"/> = scroll the list (no tap, no hold).
        /// </summary>
        void RowGestures(Label row, int index)
        {
            int pointer = -1;
            bool held = false, scrolling = false;
            float startY = 0f, startScroll = 0f;
            IVisualElementScheduledItem timer = null;
            row.RegisterCallback<PointerDownEvent>(ev =>
            {
                if (pointer != -1) return;
                pointer = ev.pointerId;
                held = scrolling = false;
                startY = ev.position.y;
                startScroll = _scroll;
                row.CapturePointer(pointer);
                if (_presets.IsUser(index))
                    timer = row.schedule.Execute(() => { held = true; OpenEditor(index); }).StartingIn((long)(HoldSeconds * 1000));
                ev.StopPropagation();
            });
            row.RegisterCallback<PointerMoveEvent>(ev =>
            {
                if (ev.pointerId != pointer || held) return;
                // Panel units: the menu is laid out in panel pixels, the event is in this element's space.
                float dy = (ev.position.y - startY) / Mathf.Max(0.01f, worldTransform.lossyScale.y);
                if (!scrolling && Mathf.Abs(dy) > ScrollSlop)
                {
                    scrolling = true;
                    timer?.Pause();
                }
                if (scrolling) SetScroll(startScroll - dy);
            });
            row.RegisterCallback<PointerUpEvent>(ev =>
            {
                if (ev.pointerId != pointer) return;
                timer?.Pause();
                if (row.HasPointerCapture(pointer)) row.ReleasePointer(pointer);
                pointer = -1;
                if (!held && !scrolling && row.ContainsPoint(ev.localPosition)) Load(index);
                ev.StopPropagation();
            });
            row.RegisterCallback<PointerCaptureOutEvent>(ev =>
            {
                if (ev.pointerId != pointer) return;
                timer?.Pause();
                pointer = -1;
            });
        }

        void Load(int index)
        {
            _presets.Load(index, _module);
            CloseRequested?.Invoke();
        }

        // ---------- rename / delete ----------

        void OpenEditor(int index)
        {
            _editing = index;
            _editTitle.text = "RENAME " + _presets.Name(index);
            _nameField.value = _presets.Name(index);
            ShowEditor();
        }

        /// <summary>"+ SAVE": asks for the new preset's name, with the next USER 00n suggested.</summary>
        void OpenSaveEditor()
        {
            _editing = SavingNew;
            _editTitle.text = $"SAVE MODULE {_module} AS";
            _nameField.value = _presets.NextUserName();
            ShowEditor();
        }

        void ShowEditor()
        {
            _deleteButton.style.display = _editing == SavingNew ? DisplayStyle.None : DisplayStyle.Flex;
            _viewport.style.display = _save.style.display = _hint.style.display = DisplayStyle.None;
            _editor.style.display = DisplayStyle.Flex;
            _nameField.schedule.Execute(() => _nameField.Focus()).StartingIn(50);
        }

        void CloseEditor()
        {
            _editing = -1;
            _editor.style.display = DisplayStyle.None;
            _viewport.style.display = _save.style.display = _hint.style.display = DisplayStyle.Flex;
            Refresh();
        }

        void ConfirmRename()
        {
            if (_editing == SavingNew)
            {
                int index = _presets.SaveNew(_module, _nameField.value);
                CloseEditor();
                _flash = index;
                ScrollToEnd();
                schedule.Execute(() => { _flash = -1; Refresh(); }).StartingIn(900);
                Refresh();
                return;
            }
            if (_editing >= 0) _presets.Rename(_editing, _nameField.value);
            CloseEditor();
        }

        void ConfirmDelete()
        {
            if (_editing >= 0) _presets.Delete(_editing);
            CloseEditor();
        }

        Label EditButton(string text, Action action, float marginLeft)
        {
            var b = new Label(text);
            b.style.flexGrow = 1;
            b.style.height = 66;
            b.style.marginLeft = marginLeft;
            b.style.fontSize = 26;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            SetRadius(b, 10f);
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                e.StopPropagation();
                action();
            });
            _editButtons.Add(b);
            return b;
        }

        void PaintField()
        {
            var input = _nameField.Q(className: TextField.inputUssClassName);
            if (input == null) return;
            Color fill = _style == 2 ? L.Backdrop : _style == 1 ? T.Body : Color.white;
            Color text = _style == 2 ? L.Cream : _style == 1 ? T.Cream : ConfigView.Ink;
            Color edge = _style == 2 ? L.Red : _style == 1 ? T.Cream : ConfigView.InkEdge;
            input.style.backgroundColor = fill;
            input.style.color = text;
            input.style.borderTopColor = input.style.borderBottomColor = edge;
            input.style.borderLeftColor = input.style.borderRightColor = edge;
            input.style.borderTopWidth = input.style.borderBottomWidth = 2;
            input.style.borderLeftWidth = input.style.borderRightWidth = 2;
            input.style.unityTextAlign = TextAnchor.MiddleLeft;
            if (ConfigView.OcrFont != null) input.style.unityFontDefinition = FontDefinition.FromFont(ConfigView.OcrFont);
        }

        /// <summary>Colours a row, button or module tab: highlighted or plain, in the current style.</summary>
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

        static void SetRadius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }
    }
}
