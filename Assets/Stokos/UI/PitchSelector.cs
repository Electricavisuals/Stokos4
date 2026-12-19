using System;
using Stokos.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// TEMPORARY (Albert, 2026-12-19): button at the centre of the panel, under the name tag, that
    /// switches the pitch model between "ALTURES 1974" (random voltage, the first reading of the
    /// recordings) and "ALTURES REAL" (the shift register of the schematics), to compare them.
    /// Remove it once a model is chosen. ("ALTURES": the OCR-A font has no Ç nor accents.)
    /// </summary>
    public sealed class PitchSelector : Label
    {
        static readonly Vector2 Centre = new Vector2(1320, 872);
        const float Width = 340f, Height = 52f;

        PitchModel _value;

        /// <summary>Raised when the user taps the button.</summary>
        public event Action<PitchModel> Changed;

        public PitchSelector()
        {
            name = "pitch-selector";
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
                Value = _value == PitchModel.Register ? PitchModel.Machine1974 : PitchModel.Register;
                Changed?.Invoke(_value);
                e.StopPropagation();
            });
            Value = PitchModel.Machine1974;
        }

        public PitchModel Value
        {
            get => _value;
            set
            {
                _value = value;
                bool machine = value == PitchModel.Register;
                text = machine ? "ALTURES REAL" : "ALTURES 1974";
                style.color = machine ? ConfigView.Paper : ConfigView.Ink;
                style.backgroundColor = machine ? ConfigView.HelpRed : ConfigView.Paper;
                var edge = new StyleColor(ConfigView.InkEdge);
                style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = edge;
            }
        }
    }
}
