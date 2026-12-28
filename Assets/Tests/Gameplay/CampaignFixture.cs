using System.Linq;
using UnityEngine;

namespace Kaoline.Tests
{
    // Single-source posts and five replies exercise variable selections and replay order.
    internal static class CampaignFixture
    {
        public static StageDefinition Create()
        {
            var stage = StageDefinition.Load();
            var source = stage.posts[0];
            stage.posts = Enumerable.Range(1, 6).Select(i =>
            {
                var post = JsonUtility.FromJson<Post>(JsonUtility.ToJson(source));
                post.id = "source" + i;
                post.media = "Prototype" + (i - 1);
                post.clues = null;
                post.time = $"09:{i:00}";
                return post;
            }).ToArray();
            stage.commentCount = 5;
            var original = stage.letters[0];
            stage.letters = Enumerable.Range(1, stage.commentCount).Select(i =>
            {
                var letter = JsonUtility.FromJson<Letter>(JsonUtility.ToJson(original));
                letter.id = "fan" + i;
                letter.link = "source2";
                letter.time = $"19:{i:00}";
                letter.good = new[] { "SWEAT" };
                return letter;
            }).ToArray();
            foreach (var face in stage.faces) face.locked = false;
            stage.trend.clueIds = new[] { "source1", "source4" };
            stage.trend.slots = null;
            stage.trend.resultMedia = null;
            stage.trend.accepted = new[] { "HAPPY" };
            return stage;
        }
    }
}
