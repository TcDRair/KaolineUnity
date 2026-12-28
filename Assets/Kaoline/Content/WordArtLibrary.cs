using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kaoline
{
    // The index owns the text and hash. This shared asset keeps the same keys across PNG moves.
    public sealed class WordArtLibrary : ScriptableObject
    {
        public StageAsset.MediaBinding[] entries = Array.Empty<StageAsset.MediaBinding>();

        internal static void Bind(Dictionary<string, Texture2D> artwork)
        {
            var library = Resources.Load<WordArtLibrary>("Kaoline/WordArtLibrary");
            if (!library) return; // Legacy projects with only WordIndex.json.
            foreach (var entry in library.entries)
                if (string.IsNullOrWhiteSpace(entry.key) || !entry.image ||
                    !artwork.TryAdd("Words/" + entry.key, entry.image))
                    throw new FormatException($"문장 그림 키 중복 또는 이미지 누락: {entry.key}");
        }
    }
}
