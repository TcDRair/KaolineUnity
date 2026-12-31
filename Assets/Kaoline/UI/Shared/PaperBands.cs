using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    // Clip the same native-size pixels into horizontal strips. Integer offsets
    // let the lower edge flex without scaling the picture or the date glyphs.
    internal sealed class PaperBands : VisualElement
    {
        readonly Image[] strips;
        readonly Texture[] frames;
        int index;

        internal PaperBands(Texture[] frames, VisualElement digits = null)
        {
            this.frames = frames;
            var texture = frames[0];
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.width = texture.width;
            style.height = texture.height;
            int count = Mathf.Min(16, texture.height);
            strips = new Image[count];
            int digitWidth = 0;
            if (digits != null)
                foreach (Image glyph in digits.Children())
                    digitWidth += glyph.image.width + (int)glyph.style.marginLeft.value.value;

            for (int i = 0; i < count; i++)
            {
                int y = i * texture.height / count;
                int end = (i + 1) * texture.height / count;
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.style.position = Position.Absolute;
                row.style.overflow = Overflow.Hidden;
                row.style.top = y;
                row.style.width = texture.width;
                row.style.height = end - y;
                Add(row);
                Image Slice(Texture pixels, int left, int top)
                {
                    var image = new Image { image = pixels, pickingMode = PickingMode.Ignore };
                    image.style.position = Position.Absolute;
                    image.style.left = left;
                    image.style.top = top - y;
                    image.style.width = pixels.width;
                    image.style.height = pixels.height;
                    row.Add(image);
                    return image;
                }
                strips[i] = Slice(texture, 0, 0);
                if (digits == null) continue;
                int x = (texture.width - digitWidth) / 2;
                foreach (Image glyph in digits.Children())
                {
                    int top = (texture.height - glyph.image.height) / 2 - 4;
                    x += (int)glyph.style.marginLeft.value.value;
                    if (end > top && y < top + glyph.image.height) Slice(glyph.image, x, top);
                    x += glyph.image.width;
                }
            }
        }

        internal static float Sway(float phase)
        {
            if (phase < .50f || phase >= .73f) return 0;
            float t = (phase - .50f) / .23f;
            return Mathf.Sin(t * Mathf.PI * 3) * (t < 2f / 3 ? 8 : 4);
        }

        internal void Bend(float phase)
        {
            float x = Sway(phase);
            for (int i = 0; i < childCount; i++)
            {
                float fraction = Mathf.InverseLerp(.35f, 1, i / (childCount - 1f));
                this[i].style.translate = new Translate(Mathf.Round(x * fraction), 0);
            }
        }

        internal void Tear(float time)
        {
            int fold = time < .15f ? 0 : time < .30f ? 1 : 2;
            for (int i = 0; i < childCount; i++)
            {
                if (fold != index) strips[i].image = frames[fold];
                float row = i / (childCount - 1f);
                float release = Mathf.InverseLerp(.30f + row * .25f, .45f + row * .25f, time);
                float bend = 1 - Mathf.InverseLerp(.83f, 1.1f, time);
                float x = -16 * (1 - row) * release * bend;
                this[i].style.translate = new Translate(Mathf.Round(x), 0);
            }
            index = fold;
        }
    }
}
