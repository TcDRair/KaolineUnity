using System.Globalization;
using UnityEngine.UIElements;

namespace Kaoline
{
    internal sealed class SpriteNumber : VisualElement
    {
        private string displayed;

        public static string Format(long value, bool signed = false)
        {
            decimal magnitude = System.Math.Abs((decimal)value);
            var sign = value < 0 ? "-" : signed && value > 0 ? "+" : "";
            if (magnitude >= 100000000) return sign + decimal.Truncate(magnitude / 100000000) + "억";
            if (magnitude >= 10000) return sign + decimal.Truncate(magnitude / 10000) + "만";
            return sign + magnitude.ToString("N0", CultureInfo.InvariantCulture);
        }

        public SpriteNumber()
        {
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.FlexStart;
        }

        public void Set(string value, int height = 40, bool pale = false)
        {
            if (displayed == value && style.height.value.value == height) return;
            displayed = value;
            Clear();
            style.height = height;
            float scale = height / 40f;
            foreach (var c in value)
            {
                var (key, width, h) = c switch
                {
                    '+' => ("Plus", 24, 40),
                    '-' => ("Minus", 24, 40),
                    ',' => ("Comma", 8, 44),
                    '만' => ("Man", 36, 44),
                    '억' => ("Eok", 32, 44),
                    '1' => ("1", 16, 40),
                    >= '0' and <= '9' => (c.ToString(), 20, 40),
                    _ => throw new System.ArgumentException(value, nameof(value))
                };
                var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
                glyph.AddToClassList((pale ? "art-Pale" : "art-Digits-") + key);
                glyph.style.width = width * scale;
                glyph.style.height = h * scale;
                glyph.style.flexShrink = 0;
                if (childCount > 0) glyph.style.marginLeft = 4 * scale;
                Add(glyph);
            }
        }
    }
}
