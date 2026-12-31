using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed class TextTokenScannerTests
    {
        private static Face FaceWith(string body) => new() { id = body, body = body };
        private static TextTokenScanner Scanner(params string[] bodies) => new(bodies.Select(FaceWith));

        [TestCase("CHEER", "( ≧ᗜ≦)")]
        [TestCase("CHEER", "(  ≧ᗜ≦)")]
        [TestCase("GASP", "ﾟ　ﾟ ( Д 　)")]
        [TestCase("GASP", "ﾟ ﾟ ( Д  )")]
        [TestCase("GASP", "ﾟ ﾟ ( Д )")]
        [TestCase("YUM", "( ˃ ̵ ᗜ˂̵ )ペロ")]
        public void LegacySpacesKeepOriginalClueBoundaries(string id, string body)
        {
            var scanner = new TextTokenScanner(StageCatalog.Load().Default.faces);
            var token = scanner.Scan("앞 " + body + " 뒤").Single(t => t.Kind == TextTokenKind.Kaomoji);
            Assert.That((token.FaceId, token.Text, token.Start), Is.EqualTo((id, body, 2)));
            Assert.That(scanner.TryFind(body, StageCatalog.Load().Default.FindFace(id).body, 0, out _), Is.True);
        }

        [Test]
        public void KeepsPlainRunsAndOriginalUtf16Offsets()
        {
            const string text = "(###) (^o^) ☀️";
            var tokens = Scanner("(^o^)").Scan(text).ToArray();
            CollectionAssert.AreEqual(new[] { "(###) ", "(^o^)", " ", "☀️" }, tokens.Select(t => t.Text));
            CollectionAssert.AreEqual(new[] { TextTokenKind.Text, TextTokenKind.Kaomoji, TextTokenKind.Text, TextTokenKind.Emoji },
                tokens.Select(t => t.Kind));
            CollectionAssert.AreEqual(new[] { 0, 6, 11, 12 }, tokens.Select(t => t.Start));
            Assert.That(tokens.Last().Length, Is.EqualTo(2));
            Assert.That(Scanner().Scan(" (###) 2026!? * ").Single().Kind, Is.EqualTo(TextTokenKind.Text));
            Assert.That(Scanner().Scan(""), Is.Empty);
        }

        [TestCase("(｡•́‿•̀｡)🍓", "(｡•́‿•̀｡)")]
        [TestCase("✨(°▽°)✨", "✨(°▽°)")]
        [TestCase("👩‍💻(^o^)", "(^o^)")]
        public void LongestFaceWinsOverShorterFacesAndEmbeddedEmoji(string full, string part)
        {
            var tokens = Scanner(part, full).Scan("(###) " + full + " (###)").ToArray();
            Assert.That(tokens.Length, Is.EqualTo(3));
            Assert.That(tokens[1].Kind, Is.EqualTo(TextTokenKind.Kaomoji));
            Assert.That(tokens[1].FaceId, Is.EqualTo(full));
            Assert.That(tokens[1].Text, Is.EqualTo(full));
        }

        [Test]
        public void PreservesJoinedAndRepeatedEmojiWithoutAbsorbingAdjacentTokens()
        {
            var expected = new[] { "☀️", "🙏", "🙏", "🙏", "🍓", "👩🏽‍💻", "👍🏽", "🇰🇷", "🇯🇵", "1️⃣", "👨‍👩‍👧‍👦" };
            var scanner = new TextTokenScanner(new[] { new Face { id = "berry", emoji = true, body = "🍓" } });
            var tokens = scanner.Scan(string.Concat(expected)).ToArray();
            CollectionAssert.AreEqual(expected, tokens.Select(t => t.Text));
            Assert.That(tokens.All(t => t.Kind == TextTokenKind.Emoji && t.FaceId == null), Is.True);
            Assert.That(tokens[4].Length, Is.EqualTo(2));
            Assert.That(scanner.TryFind("☀️🙏🙏🙏", "🙏", 2, out var last), Is.True);
            Assert.That(last.Start, Is.EqualTo(6));
            Assert.That(scanner.TryFind("☀️🙏🙏🙏", "🙏", 3, out _), Is.False);
            Assert.That(scanner.TryFind("👩🏽‍💻", "👩", 0, out _), Is.False);
        }

        [Test]
        public void NormalizationDoesNotShiftSourceSpans()
        {
            const string text = "🍓(e\u0301)☀️(가)🍓";
            var scanner = Scanner("(é)☀", "(가)");
            var tokens = scanner.Scan(text).ToArray();
            Assert.That(tokens[1].FaceId, Is.EqualTo("(é)☀"));
            Assert.That(tokens[2].FaceId, Is.EqualTo("(가)"));
            Assert.That(string.Concat(tokens.Select(t => t.Text)), Is.EqualTo(text));
            foreach (var token in tokens)
                Assert.That(text.Substring(token.Start, token.Length), Is.EqualTo(token.Text));
            Assert.That(scanner.TryFind(text, "🍓", 1, out var last), Is.True);
            Assert.That(last.Start, Is.EqualTo(text.Length - 2));
        }

        [TestCase(ClueAnchor.Body)]
        [TestCase(ClueAnchor.Comment)]
        public void ClueMustSelectAnEntireTokenInItsOwnRow(ClueAnchor anchor)
        {
            var stage = StageCatalog.Read<StageDefinition>("Demo2");
            var words = StageCatalog.Read<WordIndex>("WordIndex");
            var post = stage.posts[0];
            var berry = post.clues.Single(c => c.id == "berry");
            berry.anchor = anchor;
            berry.commentIndex = 0;
            berry.tokenText = "🍓";
            const string compound = "(^o^)🍓";
            var face = stage.FindFace("HAPPY");
            face.body = compound;
            words.entries.Single(e => e.key == face.words).body = compound;
            void SetText(string text)
            {
                if (anchor == ClueAnchor.Body) post.body = text;
                else post.comments[0].body = text;
                string key = anchor == ClueAnchor.Body ? post.words : post.comments[0].words;
                words.entries.Single(e => e.key == key).body = text;
            }
            void Validate() => StageValidator.Check(stage, words, _ => true);
            SetText(compound);
            Assert.That(Assert.Throws<FormatException>(Validate).Message, Does.Contain("berry.tokenText"));
            SetText(compound + " 🍓");
            Validate();
            berry.occurrence = 1;
            Assert.Throws<FormatException>(Validate);
            berry.occurrence = 0;
            berry.tokenText = compound;
            berry.words = face.words;
            Validate();
            if (anchor == ClueAnchor.Comment)
            {
                berry.commentIndex = -1;
                Assert.That(Assert.Throws<FormatException>(Validate).Message, Does.Contain("commentIndex"));
            }
        }

        [Test]
        public void CompoundFaceUsesRealWordArtInDraftPublicationAndReplies()
        {
            var stage = StageCatalog.Read<StageDefinition>("Demo1");
            var words = StageCatalog.Read<WordIndex>("WordIndex");
            // Use an existing word image containing both a face and a sun as a test-only face.
            var face = stage.FindFace("HAPPY");
            face.words = "DemoR2";
            face.body = words.entries.Single(e => e.key == face.words).body;
            Assert.That(face.body, Does.Contain("(^o^)").And.Contain("☀"));
            stage.trend.accepted = new[] { face.id };
            StageCatalog.ValidateStage(stage, words);
            var game = new GameSession(stage);
            foreach (var id in stage.trend.clueIds) game.Run.AddScrap(id);
            var art = new StageArt();
            var posts = new PostView(game.Run, art, true, new Overlay(new VisualElement()));
            var texture = art.Load("Words/" + face.words);
            game.Reader.Draft.Add(face.id);
            var draft = DraftView.Build(art, game.Run, game.Reader, posts.Photo(game.Run.Topic.Result(stage)), () => {}, _ => {});
            Assert.That(draft.Q("face-HAPPY").ClassListContains("draft-cell"), Is.True);
            Assert.That(draft.Q("remove-0").Q<Image>().image, Is.SameAs(texture));
            Assert.That(game.Run.PublishSymbols(game.Reader.Draft), Is.True);
            Assert.That(game.Run.UploadChange.Bonus, Is.Positive);
            Assert.That(game.Run.OpenEvening(), Is.True);
            var replies = ReplyView.Build(game, art, posts, (_, _) => new VisualElement(), () => {});
            Assert.That(replies.Q<Image>(className: "thread-symbol").image, Is.SameAs(texture));
            Assert.That(replies.Q(className: "thread-emoji"), Is.Null);
        }

        [Test]
        public void ScansHashtagsWithoutMisreadingMaskedRunsOrKeycapEmoji()
        {
            const string magic = "꒰ᐢ ֊ ⩊ ֊ ᐢ ꒱🪄⌒♡｡．";
            const string text = "(###) " + magic + " #(해시태그) 😍 ### #️⃣ #(해시태그)🍓";
            var scanner = Scanner(magic);
            var tokens = scanner.Scan(text).ToArray();
            var nonText = tokens.Where(t => t.Kind != TextTokenKind.Text).ToArray();
            CollectionAssert.AreEqual(
                new[] { magic, "#(해시태그)", "😍", "#️⃣", "#(해시태그)", "🍓" },
                nonText.Select(t => t.Text));
            CollectionAssert.AreEqual(
                new[] { TextTokenKind.Kaomoji, TextTokenKind.Hashtag, TextTokenKind.Emoji, TextTokenKind.Emoji, TextTokenKind.Hashtag, TextTokenKind.Emoji },
                nonText.Select(t => t.Kind));
            Assert.That(string.Concat(tokens.Select(t => t.Text)), Is.EqualTo(text));
            Assert.That(scanner.TryFind(text, "#(해시태그)", 0, out var first), Is.True);
            Assert.That(first.Kind, Is.EqualTo(TextTokenKind.Hashtag));
            Assert.That(scanner.TryFind(text, "#(해시태그)", 1, out var second), Is.True);
            Assert.That(second.Start, Is.GreaterThan(first.Start));
            Assert.That(scanner.TryFind(text, "###", 0, out _), Is.False);
        }

        [Test]
        public void TimelineRendersHashtagClueWithHighlightClass()
        {
            var stage = StageCatalog.Load().Default;
            var post = stage.posts[0];
            post.body = "(###) #(해시태그) (###)";
            post.clues = new[]
            {
                new Clue
                {
                    id = "tag0",
                    kind = ScrapKind.Text,
                    anchor = ClueAnchor.Body,
                    tokenText = "#(해시태그)",
                    occurrence = 0,
                    words = "DemoHAPPY",
                    polygon = post.polygon
                }
            };
            var run = new StageRun(stage);
            var art = new StageArt();
            var posts = new PostView(run, art, true, new Overlay(new VisualElement()));
            var timeline = new TimelineView(art, run, true, true, desktop: true);
            timeline.Build(true, _ => { }, () => { }, () => { }, _ => { }, _ => { }, _ => { }, () => { }, posts.Photo);
            var tagButton = timeline.Panel.Q<Button>("connect-tag0");
            Assert.That(tagButton, Is.Not.Null);
            Assert.That(tagButton.ClassListContains("hashtag-token"), Is.True);
        }

        [Test]
        public void TimelineRendersNestedRepliesAuthorBadgeCommentPhotoCutAndCrowdedComments()
        {
            var stage = StageCatalog.Load().Default;
            var sampleMedia = stage.posts.SelectMany(p => p.clues ?? Array.Empty<Clue>())
                .First(c => !string.IsNullOrEmpty(c.media)).media;
            var post = stage.posts[0];
            post.comments = new[]
            {
                new FeedComment { body = post.body, words = post.words, depth = 0 },
                new FeedComment { body = post.body, words = post.words, depth = 1, sameAsAuthor = true, media = sampleMedia },
                new FeedComment { body = post.body, words = post.words, depth = 2 }
            };
            post.clues = new[]
            {
                new Clue
                {
                    id = "reply-photo",
                    kind = ScrapKind.Image,
                    anchor = ClueAnchor.CommentPhoto,
                    commentIndex = 1,
                    media = sampleMedia,
                    polygon = post.polygon
                }
            };
            var crowded = stage.posts[1];
            crowded.crowdedComments = true;
            crowded.displayCommentCount = 999;

            var run = new StageRun(stage);
            var art = new StageArt();
            var posts = new PostView(run, art, true, new Overlay(new VisualElement()));
            var timeline = new TimelineView(art, run, true, true, desktop: true);
            timeline.Build(true, _ => { }, () => { }, () => { }, _ => { }, _ => { }, _ => { }, () => { }, posts.Photo);

            var row = timeline.Panel.Q("post-" + post.id);
            Assert.That(row.Q("feed-comment-0").ClassListContains("comment-depth-0"), Is.True);
            var reply1 = row.Q("feed-comment-1");
            Assert.That(reply1.ClassListContains("comment-depth-1"), Is.True);
            Assert.That(reply1.Q<Label>(className: "author-badge")?.text, Is.EqualTo("글쓴이"));
            Assert.That(reply1.Q<Label>(className: "comment-author")?.text, Is.EqualTo(post.author));
            Assert.That(reply1.Q<Image>("piece-reply-photo"), Is.Not.Null);
            Assert.That(reply1.Q<Button>("connect-reply-photo"), Is.Not.Null);
            Assert.That(row.Q("feed-comment-2").ClassListContains("comment-depth-2"), Is.True);

            var crowdRow = timeline.Panel.Q("post-" + crowded.id);
            Assert.That(crowdRow.Q("crowded-comments-" + crowded.id), Is.Not.Null);
            Assert.That(crowdRow.Query<Label>(className: "reaction-count").ToList().Any(l => l.text == "999+"), Is.True);
        }

        [Test]
        public void ReplyViewRendersAttachedMediaZoomAndQuoteCard()
        {
            var stage = StageCatalog.Load().OnDay(2);
            var sampleMedia = stage.posts.SelectMany(p => p.clues ?? Array.Empty<Clue>())
                .First(c => !string.IsNullOrEmpty(c.media)).media;
            Assert.That(stage.FindLetter("L20").media, Is.Null.Or.Empty);
            Assert.That(stage.FindLetter("L21").showQuote, Is.True);

            stage.FindLetter("L20").media = sampleMedia;
            var game = new GameSession(stage);
            foreach (var id in stage.trend.clueIds) game.Run.AddScrap(id);
            Assert.That(game.Run.PublishSymbols(new[] { "HAPPY" }), Is.True);
            Assert.That(game.Run.OpenEvening(), Is.True);

            var art = new StageArt();
            var host = new VisualElement();
            var overlay = new Overlay(host);
            var posts = new PostView(game.Run, art, true, overlay);
            var replies = ReplyView.Build(game, art, posts, (_, _) => new VisualElement(), () => { });

            Assert.That(replies.Q("letter-media-L20"), Is.Not.Null);
            var mediaButton = replies.Q("letter-media-L20").Q<Button>("photo-" + sampleMedia);
            Assert.That(mediaButton, Is.Not.Null);
            Assert.That(mediaButton.ClassListContains("thread-photo"), Is.True);
            Assert.That(mediaButton.Q<Image>(className: "photo-image")?.image, Is.Not.Null);
            Assert.That(replies.Q("letter-media-L21"), Is.Null);
            Assert.That(replies.Q("letter-quote-L21"), Is.Not.Null);
            Assert.That(replies.Q("letter-quote-L21").Q<Label>(className: "thread-quote-author")?.text,
                Is.EqualTo(stage.FindPost("S2").author));
            Assert.That(replies.Q("letter-quote-L21").Q<Button>(className: "thread-quote-photo"), Is.Not.Null);
        }
    }
}
