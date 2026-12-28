using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kaoline
{
    public sealed class StageAsset : ScriptableObject
    {
        [Serializable]
        public struct MediaBinding
        {
            [Tooltip("이름 변경 후에도 유지되는 호환 키입니다.")]
            public string key;
            public Texture2D image;
        }

        public CuttableScrap[] cuts = Array.Empty<CuttableScrap>();
        public StageDefinition stage = new() { version = "1", account = "@kao_kao", avatar = "avatar_player", uploadTime = "10:35" };
        public MediaBinding[] media = Array.Empty<MediaBinding>();
        // Explicit version keeps pre-migration assets and JSON-based fixtures readable.
        [HideInInspector] public bool sharedContent;
        public Author player;
        public List<PostAsset> posts = new();
        public FaceLibrary symbols;
        public List<string> disabledFaces = new();

        public IEnumerable<Post> Feed => sharedContent
            ? posts.Where(item => item).Select(item => item.post)
            : stage.posts ?? Array.Empty<Post>();

        void ResolveContent(StageDefinition copy)
        {
            if (!player || !symbols || posts.Any(p => !p))
                throw new FormatException($"[{copy.id}] 플레이어, 기호 목록 또는 게시물 참조가 없습니다.");
            if (stage.posts?.Length > 0 || stage.faces?.Length > 0)
                throw new FormatException($"[{copy.id}] 이전 데이터와 공용 참조가 섞여 있습니다.");
            player.Bind(copy);
            copy.account = player.account;
            copy.avatar = player.Key;
            copy.posts = posts.Select(asset => asset.InstantiatePost(copy)).ToArray();
            copy.letters ??= Array.Empty<Letter>();
            for (int i = 0; i < copy.letters.Length; i++)
                copy.letters[i].ResolveAuthor(copy, stage.letters[i].writer);

            var ids = new HashSet<string>();
            foreach (var face in symbols.faces)
                if (string.IsNullOrWhiteSpace(face?.id) || !ids.Add(face.id))
                    throw new FormatException($"[{copy.id}] 공용 기호 ID 누락 또는 중복: {face?.id}");
            foreach (var id in disabledFaces)
                if (!ids.Remove(id)) throw new FormatException($"[{copy.id}] 사용 제외 기호 오류: {id}");
            copy.faces = symbols.faces.Where(f => ids.Contains(f.id)).Select(f => f.Copy()).ToArray();
            if (!copy.faces.Any(face => !face.emoji && !face.locked))
                throw new FormatException($"[{copy.id}] 처음부터 답장에 쓸 수 있는 카오모지가 필요합니다.");
            foreach (var row in copy.posts.Cast<Message>().Concat(copy.letters))
                row.reveals = row.reveals?.Where(id => !disabledFaces.Contains(id)).ToArray();
        }

        public StageDefinition CreateDefinition()
        {
            var copy = JsonUtility.FromJson<StageDefinition>(JsonUtility.ToJson(stage));
            copy.artwork = new Dictionary<string, Texture2D>();
            WordArtLibrary.Bind(copy.artwork);
            foreach (var item in media)
                if (string.IsNullOrWhiteSpace(item.key) || !item.image ||
                    !copy.artwork.TryAdd("Media/" + item.key, item.image))
                    throw new FormatException($"[{copy.id}] media 키 또는 이미지 오류: {item.key}");
            if (sharedContent) ResolveContent(copy);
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
