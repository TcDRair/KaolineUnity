using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    internal sealed class StageArt
    {
        internal PanelBank Panels = new();
        private readonly Dictionary<string, Texture2D> artwork = new();

        private readonly Dictionary<string, CuttableScrap> cuts = new();
        private readonly List<Texture2D> generated = new();

        public void ReleaseCuts()
        {
            foreach (var texture in generated)
                if (Application.isPlaying) Object.Destroy(texture);
                else Object.DestroyImmediate(texture);
            generated.Clear();
            cuts.Clear();
        }

        public CuttableScrap Cut(ScrapPiece item)
        {
            if (!cuts.TryGetValue(item.id, out var cut))
            {
                var source = Load(item.Kind == ScrapKind.Image ? "Media/" + item.media : "Words/" + item.words);
                cut = PolygonScrapMasker.Create(item, source, generated);
                cuts.Add(item.id, cut);
            }
            return cut;
        }

        public void Bind(StageDefinition stage)
        {
            ReleaseCuts();
            artwork.Clear();
            if (stage.artwork == null) return;
            foreach (var pair in stage.artwork) artwork.Add(pair.Key, pair.Value);
        }

        public Texture2D Load(string path)
        {
            if (!artwork.TryGetValue(path, out var texture))
            {
                texture = Resources.Load<Texture2D>("Kaoline/" + path);
                artwork.Add(path, texture);
            }
            return texture;
        }

        public Image Picture(string path, string className)
        {
            var image = new Image { image = Load(path), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList(className);
            return image;
        }
    }
}
