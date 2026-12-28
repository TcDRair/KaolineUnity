using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kaoline
{
    [CreateAssetMenu(menuName = "Kaoline/Stage", fileName = "NewStage")]
    public sealed class StageAsset : ScriptableObject
    {
        [Serializable]
        public struct MediaBinding
        {
            [Tooltip("Media/ 접두사 없이 입력합니다. 같은 키의 사진과 아바타에 적용됩니다.")]
            public string key;
            public Texture2D image;
        }

        public CuttableScrap[] cuts = Array.Empty<CuttableScrap>();
        public StageDefinition stage = new();
        public MediaBinding[] media = Array.Empty<MediaBinding>();

        public StageDefinition CreateDefinition()
        {
            var copy = JsonUtility.FromJson<StageDefinition>(JsonUtility.ToJson(stage));
            copy.artwork = new Dictionary<string, Texture2D>();
            foreach (var item in media)
                if (string.IsNullOrWhiteSpace(item.key) || !item.image ||
                    !copy.artwork.TryAdd("Media/" + item.key, item.image))
                    throw new FormatException($"[{copy.id}] media 키 또는 이미지 오류: {item.key}");
            foreach (var cut in cuts)
            {
                var piece = cut == null || copy.posts == null ? null : copy.FindPiece(cut.postId);
                if (piece == null || piece.cut != null || !cut.ValidPath)
                    throw new FormatException($"[{copy.id}] 절취선 대상 또는 경로 오류: {cut?.postId}");
                var coords = cut.path?.Length > 0
                    ? cut.path.SelectMany(point => new[] { point.x, point.y }).ToArray()
                    : piece.Polygon;
                if (piece.clue != null) { piece.clue.cut = cut; piece.clue.polygon = coords; }
                else { piece.post.cut = cut; piece.post.polygon = coords; }
            }
            return copy;
        }
    }
}
