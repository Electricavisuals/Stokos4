using System;
using Stokos.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// TEMPORARY (Albert, 2026-12-19): button at the centre of the panel, under the name tag, that
    /// switches the sound engine's timing model between the Pd patch's and the real 1974 machine's,
    /// to compare them while the new one is tuned. Remove it once a model is chosen.
    /// </summary>
    public sealed class TimingSelector : Label
    {
        static readonly Vector2 Centre = new Vector2(1320, 872);
        const float Width = 300f, Height = 52f;

        TimingModel _value;

        /// <summary>Raised when the user taps the button.</summary>
        public event Action<TimingModel> Changed;

        public TimingSelector()
        {
            name = "timing-selector";
            style.position = Position.Absolute;
            style.left = Centre.x - Width * 0.5f;
            style.top = Centre.y - Height * 0.5f;
            style.width = Width;
            style.height = Height;
            style.unityTextAlign = TextAnchor.MiddleCenter;
            style.fontSize = 28;
            style.letterSpacing = 3;
            style.unityFontStyleAndWeight = FontStyle.Bold;
            style.borderTopLeftRadius = style.borderTopRightRadius = 10;
            style.borderBottomLeftRadius = style.borderBottomRightRadius = 10;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 3;
            if (ConfigView.OcrFont != null) style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(ConfigView.OcrFont));
            RegisterCallback<PointerDownEvent>(e =>
            {
                Value = _value == TimingModel.Patch ? TimingModel.Machine1974 : TimingModel.Patch;
                Changed?.Invoke(_value);
                e.StopPropagation();
            });
            Value = TimingModel.Patch;
        }

        public TimingModel Value
        {
            get => _value;
            set
            {
                _value = value;
                bool machine = value == TimingModel.Machine1974;
                text = machine ? "MOTOR 1974" : "MOTOR PATCH";
                style.color = machine ? ConfigView.Paper : ConfigView.Ink;
                style.backgroundColor = machine ? ConfigView.HelpRed : ConfigView.Paper;
                var edge = new StyleColor(ConfigView.InkEdge);
                style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = edge;
            }
        }
    }
}
