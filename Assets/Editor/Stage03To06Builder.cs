using System;
using System.Collections.Generic;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;

public static class Stage03To06Builder
{
    private const string SamplesFolder = "Assets/StageContent/Media/Samples/";
    private const string ContentFolder = "Assets/StageContent/";
    private const string StagesFolder = "Assets/Resources/Kaoline/Stages/";

    private static readonly float[] DefaultRect = { 0.16f, 0.18f, 0.84f, 0.18f, 0.84f, 0.80f, 0.16f, 0.80f };

    // Source art uses a 160 x 110 pixel grid. Store paths in the same coordinates as the drawings.
    private static float[] SamplePath(string name)
    {
        int[] points = name switch
        {
            "WandTV" => new[] { 38, 79, 65, 55, 60, 30, 77, 26, 94, 12, 110, 26, 128, 29, 118, 49, 102, 55, 96, 66, 80, 62, 50, 90, 39, 87 },
            "Schedule" => new[] { 26, 13, 130, 13, 130, 53, 143, 62, 143, 86, 131, 96, 111, 94, 102, 91, 26, 91 },
            "Diary" => new[] { 31, 13, 122, 13, 122, 39, 128, 39, 128, 61, 122, 61, 122, 94, 31, 94 },
            "ShopLabel" => new[] { 28, 26, 110, 26, 133, 46, 133, 65, 111, 84, 28, 84 },
            "BlankLabel" => new[] { 28, 26, 110, 26, 133, 46, 133, 65, 111, 84, 28, 84 },
            "UglySticker" => new[] { 42, 27, 84, 26, 104, 33, 112, 49, 107, 71, 89, 81, 64, 80, 42, 68 },
            "RedrawnArt" => new[] { 48, 42, 59, 28, 77, 23, 98, 28, 109, 41, 108, 63, 93, 80, 68, 83, 51, 69 },
            "MiniCrane" => new[] { 39, 18, 115, 18, 115, 50, 102, 50, 100, 56, 107, 66, 96, 67, 95, 77, 112, 88, 112, 91, 39, 91 },
            "MiniCapsule" => new[] { 53, 14, 107, 14, 112, 35, 110, 92, 50, 92, 48, 35 },
            "TinyDolls" => new[] { 10, 18, 142, 18, 149, 81, 139, 92, 18, 92 },
            "ArcadeCrane" => new[] { 23, 7, 137, 7, 137, 104, 23, 104 },
            "PinkParfait" => new[] { 45, 42, 53, 24, 69, 20, 80, 6, 94, 3, 97, 15, 116, 12, 117, 34, 112, 39, 115, 51, 95, 76, 87, 77, 102, 84, 101, 94, 59, 94, 58, 84, 74, 78, 65, 76 },
            "VillainChar" => new[] { 41, 12, 53, 13, 68, 26, 91, 26, 107, 13, 119, 12, 112, 37, 120, 38, 108, 59, 120, 90, 40, 90, 52, 59, 40, 38, 48, 37 },
            _ => throw new ArgumentException(name)
        };
        return points.Select((value, i) => Mathf.Round(value * 100000f / (i % 2 == 0 ? 160 : 110)) / 100000f).ToArray();
    }

    [MenuItem("Kaoline/Content/Build Stages 03-06 (Samples)")]
    public static void BuildAll()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        StageArtMigration.Apply();

        var facesLib = AssetDatabase.LoadAssetAtPath<FaceLibrary>(ContentFolder + "Faces.asset");
        var player = AssetDatabase.LoadAssetAtPath<Author>(ContentFolder + "Author_avatar_player.asset");
        var fan0 = AssetDatabase.LoadAssetAtPath<Author>(ContentFolder + "Author_avatar_0.asset");
        var fan1 = AssetDatabase.LoadAssetAtPath<Author>(ContentFolder + "Author_avatar_1.asset");
        var shop = AssetDatabase.LoadAssetAtPath<Author>(ContentFolder + "Author_avatar_2.asset");
        var fan3 = AssetDatabase.LoadAssetAtPath<Author>(ContentFolder + "Author_avatar_3.asset");
        var official = UpsertAuthor("Author_MagicalOfficial", "@magical_official", "Sample_Avatar_MagicalOfficial");

        var wordMap = StageCatalog.Read<WordIndex>("WordIndex").entries
            .GroupBy(e => e.body).ToDictionary(g => g.Key, g => g.First().key);
        string WordKey(string body)
        {
            if (wordMap.TryGetValue(body, out var key)) return key;
            throw new FormatException("WordIndex에 없는 문장: " + body);
        }

        Texture2D SampleTex(string key)
        {
            var path = SamplesFolder + "Sample_" + key + ".png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex) throw new FormatException("샘플 이미지 누락: " + path);
            return tex;
        }

        PostAsset MakePost(string assetName, Post post, params string[] mediaKeys)
        {
            var path = ContentFolder + assetName + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<PostAsset>(path);
            bool created = !asset;
            if (created) asset = ScriptableObject.CreateInstance<PostAsset>();
            asset.post = post;
            asset.media = mediaKeys.Distinct().Select(k => new StageAsset.MediaBinding { key = k, image = SampleTex(k) }).ToArray();
            TextClueCandidates.RegisterAll(asset.post, facesLib.faces, out var missing);
            if (missing.Length > 0)
                throw new FormatException($"[{assetName}] 문장 그림 미등록 텍스트 객체: " + string.Join(", ", missing.Select(m => m.tokenText)));
            if (created) AssetDatabase.CreateAsset(asset, path);
            else EditorUtility.SetDirty(asset);
            return asset;
        }

        Reaction React(string text) => new() { text = text, desktopText = text, media = "" };

        Letter MakeLetter(string id, string time, Author writer, string link, string body, string[] best, string[] good,
            string media = "", string[] reveals = null, bool showQuote = false) => new()
        {
            id = id, time = time, writer = writer, link = link, body = body, words = WordKey(body),
            media = media, reveals = reveals ?? Array.Empty<string>(), showQuote = showQuote,
            best = best, good = good,
            superReaction = React(id.Last() switch { '0' => "(###)!! (^o^)/", '1' => "(###) (*^▽^*)!!", _ => "(###)!! (≧▽≦)" }),
            goodReaction = React(id.Last() switch { '0' => "(###) (^-^)", '1' => "(###) (^_^)/", _ => "(###) (^_^)" }),
            wrongReaction = React(id.Last() switch { '0' => "(###)... (T_T)", '1' => "(###)? (·_·)", _ => "(###)... (>_<)" })
        };

        Rewards DefaultRewards() => new()
        {
            upload = new Delta { followers = 40, suspicion = 0 },
            superReply = new Delta { followers = 15, suspicion = -5 },
            goodReply = new Delta { followers = 5, suspicion = 0 },
            wrongReply = new Delta { followers = 0, suspicion = 10 },
            bonus = 20
        };

        StageAsset UpsertStage(string assetName, StageDefinition def, PostAsset[] posts, params string[] mediaKeys)
        {
            var path = StagesFolder + assetName + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<StageAsset>(path);
            bool created = !asset;
            if (created) asset = ScriptableObject.CreateInstance<StageAsset>();
            asset.sharedContent = true;
            asset.player = player;
            asset.symbols = facesLib;
            asset.disabledFaces = new List<string>();
            asset.posts = posts.ToList();
            asset.stage = def;
            asset.media = mediaKeys.Distinct().Select(k => new StageAsset.MediaBinding { key = k, image = SampleTex(k) }).ToArray();
            asset.cuts = Array.Empty<CuttableScrap>();
            if (created) AssetDatabase.CreateAsset(asset, path);
            else EditorUtility.SetDirty(asset);
            return asset;
        }

        // ==================== STAGE 03: 마법소녀 애니 첫 방영 ====================
        var s3p1 = MakePost("Stage03_P1", new Post
        {
            writer = official, id = "M1", time = "09:10", likes = 320, polygon = DefaultRect,
            body = "(###) ꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡． #(해시태그)",
            words = WordKey("(###) ꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡． #(해시태그)"),
            reveals = new[] { "MAGIC" },
            comments = new[]
            {
                new FeedComment { body = "(###) (˶♡‿♡˶)", words = WordKey("(###) (˶♡‿♡˶)"), depth = 0 },
                new FeedComment { body = "꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡． 😍😍😍", words = WordKey("꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡． 😍😍😍"), depth = 0 },
                new FeedComment { body = "(###) !!!!!!!!!!!!!!!!!!!", words = WordKey("(###) !!!!!!!!!!!!!!!!!!!"), depth = 0 }
            }
        });
        var s3p2 = MakePost("Stage03_P2", new Post
        {
            writer = fan0, id = "M2", time = "09:28", likes = 148, polygon = DefaultRect,
            body = "꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡． (###)!!!!!!",
            words = WordKey("꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡． (###)!!!!!!"),
            reveals = new[] { "DASH" },
            clues = new[] { new Clue { id = "s03_wand", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S03_WandTV", polygon = SamplePath("WandTV") } },
            comments = new[]
            {
                new FeedComment { body = "(°▽°)💡!", words = WordKey("(°▽°)💡!"), depth = 0 },
                new FeedComment { body = "ε=ε=(っ*´□`)っ ε=ε=(っ*´□`)っ ε=ε=(っ*´□`)っ", words = WordKey("ε=ε=(っ*´□`)っ ε=ε=(っ*´□`)っ ε=ε=(っ*´□`)っ"), depth = 0 }
            }
        }, "S03_WandTV");
        var s3p3 = MakePost("Stage03_P3", new Post
        {
            writer = official, id = "M3", time = "09:45", likes = 412, polygon = DefaultRect,
            body = "(###) #(해시태그)",
            words = WordKey("(###) #(해시태그)"),
            clues = new[] { new Clue { id = "s03_sched", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S03_Schedule", polygon = SamplePath("Schedule") } }
        }, "S03_Schedule");

        string[] s3Tags = new[] { s3p1, s3p3 }.SelectMany(p => p.post.clues).Where(c => c.tokenText == "#(해시태그)").Select(c => c.id).ToArray();
        string[] s3Magics = new[] { s3p1, s3p2 }.SelectMany(p => p.post.clues).Where(c => c.tokenText == "꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡．").Select(c => c.id).ToArray();

        var stage03 = UpsertStage("Stage03", new StageDefinition
        {
            id = "magic-premiere", title = "마법소녀 애니 첫 방영", version = "1", order = 3, day = 3,
            theme = "twitter", rules = "pilot-v1", uploadTime = "10:35", commentCount = 3,
            rewards = DefaultRewards(),
            trend = new Trend
            {
                title = "마법소녀 첫 화 시청 인증",
                response = "(###) ꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡．",
                responseWords = WordKey("(###) ꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡．"),
                resultMedia = "S03_Result",
                slots = new[] { ScrapKind.Text },
                clueIds = new[] { s3Tags[0] },
                alternatives = new[]
                {
                    new ClueCombination { required = new[] { new ClueGroup { pieceIds = s3Tags } } },
                    new ClueCombination { required = new[] { new ClueGroup { pieceIds = s3Magics } } }
                },
                accepted = new[] { "MAGIC" }
            },
            letters = new[]
            {
                MakeLetter("L30", "19:10", fan1, "M1", "(###)!!! ( ≧ᗜ≦)",
                    new[] { "MAGIC" }, new[] { "SPARK", "HAPPY" }, reveals: new[] { "CHEER" }),
                MakeLetter("L31", "19:18", fan3, "M2", "(###) 👗😏😏🥵🥵👗",
                    new[] { "SWEAT" }, new[] { "RAGE", "GASP", "SHOCK" }),
                MakeLetter("L32", "19:26", fan0, "M3", "(###) 🩷🩷🩷",
                    new[] { "ADORING", "CHEER" }, new[] { "HAPPY", "MAGIC", "SPARK" }, media: "S03_Night3")
            }
        }, new[] { s3p1, s3p2, s3p3 }, "S03_Result", "S03_Night3");

        // ==================== STAGE 04: 하얀 견출지 DIY 스티커 ====================
        var s4p1 = MakePost("Stage04_P1", new Post
        {
            writer = fan0, id = "D1", time = "09:12", likes = 205, polygon = DefaultRect,
            body = "(###) (୨ˊ ³ `)ᐣ✎ ﹏",
            words = WordKey("(###) (୨ˊ ³ `)ᐣ✎ ﹏"),
            reveals = new[] { "WRITE", "PAT" },
            clues = new[] { new Clue { id = "s04_diary", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S04_Diary", polygon = SamplePath("Diary") } },
            comments = new[]
            {
                new FeedComment { body = "(###) ！！(゜ロ゜ノ)ノ ???", words = WordKey("(###) ！！(゜ロ゜ノ)ノ ???"), depth = 0 },
                new FeedComment { body = "💸💸😇😇 。・゚ ・(ノД')・゚ ・。", words = WordKey("💸💸😇😇 。・゚ ・(ノД')・゚ ・。"), depth = 1, sameAsAuthor = true },
                new FeedComment { body = "(###)……. ( *´・ω)/(；д； )", words = WordKey("(###)……. ( *´・ω)/(；д； )"), depth = 2 }
            }
        }, "S04_Diary");
        var s4p2 = MakePost("Stage04_P2", new Post
        {
            writer = shop, id = "D2", time = "09:30", likes = 164, polygon = DefaultRect,
            body = "(###)!!!!!!!",
            words = WordKey("(###)!!!!!!!"),
            reveals = new[] { "THUMBS" },
            clues = new[]
            {
                new Clue { id = "s04_shoplabel", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S04_ShopLabel", polygon = SamplePath("ShopLabel") },
                new Clue { id = "s04_blanklabel", kind = ScrapKind.Image, anchor = ClueAnchor.CommentPhoto, commentIndex = 1, media = "S04_BlankLabel", polygon = SamplePath("BlankLabel") }
            },
            comments = new[]
            {
                new FeedComment { body = "(###)?", words = WordKey("(###)?"), depth = 0 },
                new FeedComment { body = "(###)! ദ്ദി*ˊᗜˋ*)", words = WordKey("(###)! ദ്ദി*ˊᗜˋ*)"), depth = 1, sameAsAuthor = true, media = "S04_BlankLabel" }
            }
        }, "S04_ShopLabel", "S04_BlankLabel");
        var s4p3 = MakePost("Stage04_P3", new Post
        {
            writer = fan1, id = "D3", time = "09:50", likes = 188, polygon = DefaultRect,
            body = "(###)!! (￣д￣)=3",
            words = WordKey("(###)!! (￣д￣)=3"),
            reveals = new[] { "SIGH" },
            clues = new[]
            {
                new Clue { id = "s04_ugly", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S04_UglySticker", polygon = SamplePath("UglySticker") },
                new Clue { id = "s04_redrawn", kind = ScrapKind.Image, anchor = ClueAnchor.CommentPhoto, commentIndex = 0, media = "S04_RedrawnArt", polygon = SamplePath("RedrawnArt") }
            },
            comments = new[]
            {
                new FeedComment { body = "(###)", words = WordKey("(###)"), depth = 0, media = "S04_RedrawnArt" },
                new FeedComment { body = "ε=ε=(っ*´□`)っ ε=ε=(っ*´□`)っ ε=ε=(っ*´□`)っ", words = WordKey("ε=ε=(っ*´□`)っ ε=ε=(っ*´□`)っ ε=ε=(っ*´□`)っ"), depth = 1 },
                new FeedComment { body = "(˶♡‿♡˶) (˶♡‿♡˶) (˶♡‿♡˶)", words = WordKey("(˶♡‿♡˶) (˶♡‿♡˶) (˶♡‿♡˶)"), depth = 1 }
            }
        }, "S04_UglySticker", "S04_RedrawnArt");

        var stage04 = UpsertStage("Stage04", new StageDefinition
        {
            id = "diy-sticker", title = "하얀 견출지 DIY 스티커", version = "1", order = 4, day = 4,
            theme = "twitter", rules = "pilot-v1", uploadTime = "10:35", commentCount = 3,
            rewards = DefaultRewards(),
            trend = new Trend
            {
                title = "하얀 견출지 직접 그린 스티커",
                response = "(###) (୨ˊ ³ `)ᐣ✎ ﹏",
                responseWords = WordKey("(###) (୨ˊ ³ `)ᐣ✎ ﹏"),
                resultMedia = "S04_Result",
                slots = new[] { ScrapKind.Image, ScrapKind.Image },
                clueIds = new[] { "s04_blanklabel", "s04_redrawn" },
                accepted = new[] { "WRITE" }
            },
            letters = new[]
            {
                MakeLetter("L40", "19:10", fan3, "D1", "(°▽°)💡! ❤️❤️❤️",
                    new[] { "CHEER" }, new[] { "SPARK", "THUMBS", "HAPPY", "ADORING" }),
                MakeLetter("L41", "19:19", fan0, "D2", "(###) ദ്ദി*ˊᗜˋ*)",
                    new[] { "ADORING", "THUMBS", "DASH" }, new[] { "HAPPY", "CHEER", "JOY", "SPARK" }, media: "S04_Night2"),
                MakeLetter("L42", "19:27", fan1, "D3", "(###) (ToT) 。・゚ ・(ノД')・゚ ・。",
                    new[] { "PAT" }, Array.Empty<string>())
            }
        }, new[] { s4p1, s4p2, s4p3 }, "S04_Result", "S04_Night2");

        // ==================== STAGE 05: 미니 크레인 인형뽑기 ====================
        var s5p1 = MakePost("Stage05_P1", new Post
        {
            writer = fan3, id = "C1", time = "09:15", likes = 231, polygon = DefaultRect,
            body = "(###) ദ്ദി*ˊᗜˋ*)",
            words = WordKey("(###) ദ്ദി*ˊᗜˋ*)"),
            clues = new[]
            {
                new Clue { id = "s05_minicrane", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S05_MiniCrane", polygon = SamplePath("MiniCrane") },
                new Clue { id = "s05_capsule", kind = ScrapKind.Image, anchor = ClueAnchor.CommentPhoto, commentIndex = 0, media = "S05_MiniCapsule", polygon = SamplePath("MiniCapsule") }
            },
            comments = new[]
            {
                new FeedComment { body = "(###)!! (^o^)", words = WordKey("(###)!! (^o^)"), depth = 0, media = "S05_MiniCapsule" },
                new FeedComment { body = "(°▽°)💡!", words = WordKey("(°▽°)💡!"), depth = 1 }
            }
        }, "S05_MiniCrane", "S05_MiniCapsule");
        var s5p2 = MakePost("Stage05_P2", new Post
        {
            writer = fan0, id = "C2", time = "09:33", likes = 194, polygon = DefaultRect,
            body = "(###) (˶♡‿♡˶) (###) (￣д￣)=3",
            words = WordKey("(###) (˶♡‿♡˶) (###) (￣д￣)=3"),
            clues = new[] { new Clue { id = "s05_tinydolls", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S05_TinyDolls", polygon = SamplePath("TinyDolls") } },
            comments = new[]
            {
                new FeedComment { body = "(###)?!?!?! ﾟ ﾟ ( Д  )", words = WordKey("(###)?!?!?! ﾟ ﾟ ( Д  )"), depth = 0 }
            }
        }, "S05_TinyDolls");
        var s5p3 = MakePost("Stage05_P3", new Post
        {
            writer = fan1, id = "C3", time = "09:52", likes = 175, polygon = DefaultRect,
            body = "(###)!!!!! ⁽⁽(૭ꐦ •̀Д•́ )૭*⁾⁾",
            words = WordKey("(###)!!!!! ⁽⁽(૭ꐦ •̀Д•́ )૭*⁾⁾"),
            reveals = new[] { "FURY" },
            clues = new[] { new Clue { id = "s05_arcade", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S05_ArcadeCrane", polygon = SamplePath("ArcadeCrane") } },
            comments = new[]
            {
                new FeedComment { body = "(###) ( *´・ω)/(；д； )", words = WordKey("(###) ( *´・ω)/(；д； )"), depth = 0 }
            }
        }, "S05_ArcadeCrane");

        var stage05 = UpsertStage("Stage05", new StageDefinition
        {
            id = "mini-crane", title = "미니 크레인 인형뽑기", version = "1", order = 5, day = 5,
            theme = "twitter", rules = "pilot-v1", uploadTime = "10:35", commentCount = 2,
            rewards = DefaultRewards(),
            trend = new Trend
            {
                title = "미니 크레인 작은 인형 뽑기",
                response = "(###) ദ്ദി*ˊᗜˋ*)",
                responseWords = WordKey("(###) ദ്ദി*ˊᗜˋ*)"),
                resultMedia = "S05_Result",
                slots = new[] { ScrapKind.Image, ScrapKind.Image },
                clueIds = new[] { "s05_minicrane", "s05_tinydolls" },
                accepted = new[] { "BUN", "JOY", "THUMBS" }
            },
            letters = new[]
            {
                MakeLetter("L50", "19:12", fan0, "C1", "(###) ε=ε=(っ*´□`)っ",
                    new[] { "THUMBS", "CHEER" }, new[] { "HAPPY", "ADORING" }),
                MakeLetter("L51", "19:24", fan3, "C2", "(###) (^^;",
                    new[] { "GASP", "SHOCK", "CHEER" }, new[] { "HAPPY" }, media: "S05_Night2")
            }
        }, new[] { s5p1, s5p2, s5p3 }, "S05_Result", "S05_Night2");

        // ==================== STAGE 06: 악역 컨셉 파르페 ====================
        var s6p1 = MakePost("Stage06_P1", new Post
        {
            writer = official, id = "V1", time = "09:11", likes = 510, polygon = DefaultRect,
            body = "(###) 🍨🍨🍨 ꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡． #(해시태그)",
            words = WordKey("(###) 🍨🍨🍨 ꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡． #(해시태그)"),
            comments = new[]
            {
                new FeedComment { body = "(###) (˶♡‿♡˶)", words = WordKey("(###) (˶♡‿♡˶)"), depth = 0 },
                new FeedComment { body = "ε=ε=(っ*´□`)っ (###)!!!", words = WordKey("ε=ε=(っ*´□`)っ (###)!!!"), depth = 0 },
                new FeedComment { body = "(###) 💜💜? 😤😤😤", words = WordKey("(###) 💜💜? 😤😤😤"), depth = 0 }
            }
        });
        var s6p2 = MakePost("Stage06_P2", new Post
        {
            writer = fan0, id = "V2", time = "09:29", likes = 264, polygon = DefaultRect,
            body = "(###) 🩷🩷🩷 ꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡．",
            words = WordKey("(###) 🩷🩷🩷 ꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡．"),
            clues = new[] { new Clue { id = "s06_parfait", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S06_PinkParfait", polygon = SamplePath("PinkParfait") } },
            comments = new[]
            {
                new FeedComment { body = "(###) ( ˃ ̵ ᗜ˂̵ )ペロ", words = WordKey("(###) ( ˃ ̵ ᗜ˂̵ )ペロ"), depth = 0 },
                new FeedComment { body = "(###) 💜💜 (ToT)", words = WordKey("(###) 💜💜 (ToT)"), depth = 0 },
                new FeedComment { body = "(###)!!! 。・゚ ・(ノД')・゚ ・。", words = WordKey("(###)!!! 。・゚ ・(ノД')・゚ ・。"), depth = 1, sameAsAuthor = true }
            }
        }, "S06_PinkParfait");
        var s6p3 = MakePost("Stage06_P3", new Post
        {
            writer = official, id = "V3", time = "09:48", likes = 999, polygon = DefaultRect,
            displayCommentCount = 999, crowdedComments = true,
            body = "(###) (◕ᴗ◕)ψ♡☆ #(해시태그)",
            words = WordKey("(###) (◕ᴗ◕)ψ♡☆ #(해시태그)"),
            reveals = new[] { "VILLAIN" },
            clues = new[] { new Clue { id = "s06_villain", kind = ScrapKind.Image, anchor = ClueAnchor.Photo, media = "S06_VillainChar", polygon = SamplePath("VillainChar") } }
        }, "S06_VillainChar");

        string villainTxtId = s6p3.post.clues.First(c => c.tokenText == "(◕ᴗ◕)ψ♡☆").id;
        string[] iceIds = s6p1.post.clues.Where(c => c.tokenText == "🍨").Select(c => c.id).ToArray();

        var stage06 = UpsertStage("Stage06", new StageDefinition
        {
            id = "villain-parfait", title = "악역 컨셉 파르페", version = "1", order = 6, day = 6,
            theme = "twitter", rules = "pilot-v1", uploadTime = "10:35", commentCount = 3,
            rewards = DefaultRewards(),
            trend = new Trend
            {
                title = "보라 톤 악역 컨셉 파르페",
                response = "(###) (◕ᴗ◕)ψ♡☆",
                responseWords = WordKey("(###) (◕ᴗ◕)ψ♡☆"),
                resultMedia = "S06_Result",
                slots = new[] { ScrapKind.Image, ScrapKind.Text },
                clueIds = new[] { "s06_parfait", villainTxtId },
                alternatives = new[]
                {
                    new ClueCombination
                    {
                        required = new[]
                        {
                            new ClueGroup { pieceIds = new[] { "s06_villain" } },
                            new ClueGroup { pieceIds = iceIds }
                        }
                    }
                },
                accepted = new[] { "VILLAIN" }
            },
            letters = new[]
            {
                MakeLetter("L60", "19:10", fan1, "V3", "(###) !!!!!!!!!!!!!!!!!… †(###)†",
                    new[] { "ADORING", "CHEER", "VILLAIN", "THUMBS" }, new[] { "HAPPY" }),
                MakeLetter("L61", "19:19", fan3, "V1", "(###)???? ε=ε=(っ*´□`)っ",
                    new[] { "ADORING", "CHEER", "VILLAIN", "THUMBS" }, new[] { "HAPPY" }),
                MakeLetter("L62", "19:28", fan0, "V2", "(###) 🩷🩷 😤😤😤",
                    new[] { "SIGH", "FURY" }, new[] { "SWEAT", "RAGE", "SOB", "TEAR" })
            }
        }, new[] { s6p1, s6p2, s6p3 }, "S06_Result");

        // Register Stages 01~06 in Campaign.asset
        var campaign = AssetDatabase.LoadAssetAtPath<CampaignStages>("Assets/Resources/Kaoline/Campaign.asset");
        var demo1 = AssetDatabase.LoadAssetAtPath<StageAsset>(StagesFolder + "Demo1.asset");
        var demo2 = AssetDatabase.LoadAssetAtPath<StageAsset>(StagesFolder + "Demo2.asset");
        campaign.stages = new[] { demo1, demo2, stage03, stage04, stage05, stage06 };
        EditorUtility.SetDirty(campaign);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        foreach (var s in campaign.stages)
            StageLibrary.Validate(s);
        Debug.Log($"Stage03~06 생성 및 Campaign 6개 스테이지 검증 완료!");
    }

    private static Author UpsertAuthor(string assetName, string account, string sampleTexName)
    {
        var path = ContentFolder + assetName + ".asset";
        var author = AssetDatabase.LoadAssetAtPath<Author>(path);
        bool created = !author;
        if (created) author = ScriptableObject.CreateInstance<Author>();
        author.account = account;
        author.avatar = AssetDatabase.LoadAssetAtPath<Texture2D>(SamplesFolder + sampleTexName + ".png");
        if (!author.avatar) throw new FormatException("아바타 샘플 누락: " + sampleTexName);
        if (created) AssetDatabase.CreateAsset(author, path);
        else EditorUtility.SetDirty(author);
        return author;
    }
}
