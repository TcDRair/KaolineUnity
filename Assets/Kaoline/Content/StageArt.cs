using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    internal sealed class StageArt
    {
        private readonly Dictionary<string, Texture2D> artwork = new();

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
