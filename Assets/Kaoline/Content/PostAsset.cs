using System;
using UnityEngine;

namespace Kaoline
{
    [CreateAssetMenu(menuName = "Kaoline/Post")]
    public sealed class PostAsset : ScriptableObject
    {
        public Post post = new();
        public StageAsset.MediaBinding[] media = Array.Empty<StageAsset.MediaBinding>();

        internal Post InstantiatePost(StageDefinition copy)
        {
            var result = JsonUtility.FromJson<Post>(JsonUtility.ToJson(post));
            result.ResolveAuthor(copy, post.writer);
            if (post.comments != null && result.comments != null)
            {
                for (int i = 0; i < post.comments.Length && i < result.comments.Length; i++)
                {
                    var writer = post.comments[i]?.writer;
                    if (!writer) continue;
                    writer.Bind(copy);
                    result.comments[i].author = writer.account;
                    result.comments[i].avatar = writer.Key;
                    result.comments[i].writer = null;
                }
            }
            foreach (var binding in media)
                if (result.media == binding.key ||
                    Array.Exists(result.clues ?? Array.Empty<Clue>(), c => c.media == binding.key) ||
                    Array.Exists(result.comments ?? Array.Empty<FeedComment>(), c => c.media == binding.key))
                    copy.BindMedia(binding.key, binding.image);
            return result;
        }
    }
}
