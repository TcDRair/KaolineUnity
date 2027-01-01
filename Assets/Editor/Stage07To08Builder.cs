using System;
using System.Linq;
using Kaoline;
using UnityEditor;

public static class Stage07To08Builder
{
    [MenuItem("Kaoline/Content/Build Stages 07-08 (Samples)")]
    public static void BuildAll()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        new SampleStages().Build07To08();
    }
}

internal sealed partial class SampleStages
{
    internal void Build07To08()
    {
        var words = StageCatalog.Read<WordIndex>("WordIndex").entries.ToDictionary(e => e.key, e => e.body);
        FeedComment Comment(string key, int depth = 0, Author writer = null, bool same = false, string media = "") =>
            new() { body = words[key], words = key, depth = depth, writer = writer, sameAsAuthor = same, media = media };

        // Points use the 160 × 110 source grid, with the origin at the top left.
        Clue Photo(string id, string media, params int[] points) => new()
        {
            id = id, kind = ScrapKind.Image, media = media, anchor = ClueAnchor.Photo,
            polygon = points.Select((p, i) => p / (i % 2 == 0 ? 160f : 110f)).ToArray()
        };

        PostAsset Add(int day, int number, Author author, string key, Clue[] pictures, FeedComment[] comments,
            bool crowded = false, string reveal = null, string quote = null)
        {
            var post = new Post
            {
                id = $"S{day}P{number}", writer = author, time = $"09:{(4 - number) * 15:00}",
                body = words[key], words = key, likes = crowded ? 999 : 127 + number * 27,
                comments = comments, crowdedComments = crowded, displayCommentCount = crowded ? 999 : 0,
                clues = pictures, reveals = reveal == null ? Array.Empty<string>() : new[] { reveal },
                link = quote, quoteCommentIndex = quote == null ? -1 : 0
            };
            return MakePost($"Stage{day:00}_P{number}", post, pictures.Select(c => c.media).ToArray());
        }

        var retro = Add(7, 1, fan0, "S07_P1", new[]
        {
            Photo("s07_retro", "S07_RetroPurikura", 38,5, 123,5, 123,105, 38,105)
        }, new[]
        {
            Comment("S07_P1_C1", writer: fan1), Comment("DemoSOB", 1, same: true), Comment("S07_P1_C3")
        });
        var queue = Photo("s07_queue", "S07_BarQueue", 0,36, 160,36, 160,110, 0,110);
        queue.anchor = ClueAnchor.CommentPhoto;
        queue.commentIndex = 2;
        var neon = Add(7, 2, fan3, "S07_P2", new[]
        {
            Photo("s07_bar", "S07_NeonBar", 0,7, 160,7, 160,58, 116,58, 109,77, 0,77), queue
        }, new[]
        {
            Comment("S07_P2_C1"), Comment("S07_P2_C2"), Comment("S07_P2_C3", 1, media: queue.media),
            Comment("S07_P2_C4", 2)
        }, crowded: true, reveal: "SMIRK");
        var modern = Add(7, 3, fan1, "S07_P3", new[]
        {
            Photo("s07_modern", "S07_ModernPurikura", 38,6, 122,6, 122,104, 38,104)
        }, new[] { Comment("S07_P3_C1"), Comment("S07_P3_C2") }, quote: retro.post.id);

        var collab = Add(8, 1, shop, "S08_P1", new[]
        {
            Photo("s08_console", "S08_CollabConsole", 13,50, 96,50, 96,91, 13,91)
        }, new[] { Comment("S08_P1_C1"), Comment("S08_P1_C2"), Comment("S08_P1_C3") }, crowded: true);
        var arcade = Add(8, 2, fan0, "S08_P2", new[]
        {
            Photo("s08_taiko", "S08_Taiko", 33,11, 127,11, 128,98, 32,98),
            Photo("s08_pump", "S08_Pump", 40,5, 120,5, 120,64, 135,64, 135,96, 141,104,
                19,104, 26,96, 26,64, 40,64)
        }, new[]
        {
            Comment("S08_P2_C1"), Comment("S08_P2_C2"), Comment("S08_P2_C3", 1),
            Comment("S08_P2_C3", 1), Comment("S08_P2_C3", 1)
        });
        var cosplay = Add(8, 3, fan3, "Hashtag_Magic", new[]
        {
            Photo("s08_cosplay", "S08_Cosplay", 65,29, 95,29, 107,41, 100,53, 93,49, 91,63, 111,87,
                97,92, 80,90, 61,92, 49,87, 69,63, 67,49, 60,53, 53,41)
        }, new[] { Comment("S08_P3_C1"), Comment("S08_P3_C2") }, crowded: true);

        StageAsset Day(int day, string id, string title, PostAsset[] posts, string[] answer, string bonus,
            Letter[] letters)
        {
            var face = facesLib.faces.Single(f => f.id == bonus);
            var result = $"S{day:00}_Result";
            var media = letters.Select(l => l.media).Where(m => !string.IsNullOrEmpty(m)).Append(result);
            return UpsertStage($"Stage{day:00}", new StageDefinition
            {
                id = id, title = title, version = "1", order = day, day = day,
                theme = "twitter", rules = "pilot-v1", uploadTime = "10:35", rewards = DefaultRewards(),
                commentCount = letters.Length, letters = letters,
                trend = new Trend
                {
                    title = title, response = face.body, responseWords = face.words, resultMedia = result,
                    slots = new[] { ScrapKind.Image, ScrapKind.Image }, clueIds = answer, accepted = new[] { bonus }
                }
            }, posts, media.ToArray());
        }

        var seven = Day(7, "neon-selfie", "네온 스티커 셀카", new[] { retro, neon, modern },
            new[] { "s07_bar", "s07_modern" }, "SPARK", new[]
            {
                MakeLetter("L70", "19:10", fan0, retro.post.id, words["DemoS2"],
                    new[] { "PAT" }, Array.Empty<string>(), "S07_Night1"),
                MakeLetter("L71", "19:19", fan1, neon.post.id, words["S07_L2"],
                    new[] { "SMIRK" }, new[] { "SWEAT", "GASP", "SHOCK" }),
                MakeLetter("L72", "19:28", fan3, modern.post.id, words["S07_L3"],
                    new[] { "FURY", "RAGE", "SIGH" }, new[] { "SWEAT" })
            });
        var eight = Day(8, "cosplay-dance", "마법소녀 코스프레 펌프 인증", new[] { collab, arcade, cosplay },
            new[] { "s08_pump", "s08_cosplay" }, "MAGIC", new[]
            {
                MakeLetter("L80", "19:10", fan1, cosplay.post.id, words["S08_L1"],
                    new[] { "CHEER", "ADORING" }, new[] { "HAPPY", "THUMBS" }),
                MakeLetter("L81", "19:19", fan3, collab.post.id, words["S08_L2"],
                    new[] { "RAGE", "SIGH", "FURY" }, Array.Empty<string>()),
                MakeLetter("L82", "19:28", fan0, arcade.post.id, words["S08_L3"],
                    new[] { "ADORING", "CHEER" }, new[] { "HAPPY", "THUMBS" })
            });
        Register(seven, eight);
    }
}
