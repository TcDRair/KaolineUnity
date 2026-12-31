using System;
using System.Linq;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageRulesTests
    {
        [Test]
        public void CampaignStartsWithRabbitAndContinuesToBerry()
        {
            var catalog = StageCatalog.Load();
            Assert.That(catalog.calendarDays, Is.EqualTo(20));
            Assert.That(catalog.Stages.Select(stage => stage.id),
                Is.EqualTo(new[] { "rain-rabbit", "berry-cafe", "magic-premiere", "diy-sticker", "mini-crane", "villain-parfait",
                    "neon-selfie", "cosplay-dance" }));
            Assert.That(catalog.Default, Is.SameAs(catalog.OnDay(1)));
            Assert.That(catalog.OnDay(1).letters.Length, Is.EqualTo(1));
            Assert.That(catalog.OnDay(2).letters.Length, Is.EqualTo(3));
        }

        [TestCase("ADORING", Judgment.Super)]
        [TestCase("YUM", Judgment.Super)]
        [TestCase("HAPPY", Judgment.Good)]
        [TestCase("SOB", Judgment.Wrong)]
        public void CafeRepliesUnlockFacesAndGradeTheThirdComment(string answer, Judgment grade)
        {
            var day = StageCatalog.Load().OnDay(2);
            var run = new StageRun(day);
            run.Witness(day.FindPost("S2"));
            Assert.That(run.AddScrap("berry"), Is.EqualTo(Connection.Found));
            Assert.That(run.PublishSymbols(new[] { "YUM" }), Is.True);
            Assert.That(run.OpenEvening(), Is.True);
            Assert.That(run.Available(day.FindFace("ADORING")), Is.False);
            Assert.That(run.Available(day.FindFace("SPARK")), Is.False);
            foreach (var letter in run.Upload.Comments) run.Witness(letter);
            Assert.That(run.Available(day.FindFace("ADORING")), Is.True);
            Assert.That(run.Available(day.FindFace("SPARK")), Is.True);
            Assert.That(run.Reply("L20", "HAPPY"), Is.EqualTo(Judgment.Super));
            Assert.That(run.Reply("L21", "SOB"), Is.EqualTo(Judgment.Super));
            Assert.That(run.Reply("L22", answer), Is.EqualTo(grade));
            Assert.That(run.Complete, Is.True);
        }

        [Test]
        public void OnlyRabbitPhotosOneAndThreeMatchInEitherOrder()
        {
            var stage = StageCatalog.Load().Default;
            for (int a = 0; a < 4; a++)
            for (int b = 0; b < 4; b++)
            {
                var run = new StageRun(stage);
                Assert.That(run.AddScrap("photo" + a), Is.EqualTo(Connection.Partial));
                bool hit = a == 1 && b == 3 || a == 3 && b == 1;
                var expected = a == b ? Connection.Invalid : hit ? Connection.Found : Connection.Miss;
                Assert.That(run.AddScrap("photo" + b), Is.EqualTo(expected), $"{a} {b}");
                Assert.That(run.HasDraft, Is.EqualTo(hit));
                Assert.That((run.Followers, run.Suspicion), Is.EqualTo((0, 0)));
            }
        }

        [TestCase(0, "HAPPY", 40)]
        [TestCase(1, "HAPPY", 40)]
        [TestCase(1, "BUN", 60)]
        [TestCase(30, "BUN", 60)]
        public void RabbitRequiresOneUploadAndPaysAtMostOneBonus(int count, string symbol, int expected)
        {
            var stage = StageCatalog.Load().Default;
            var run = new StageRun(stage);
            Assert.That(run.OpenEvening(), Is.False);
            run.AddScrap("photo3");
            Assert.That(run.PublishSymbols(new[] { "HAPPY" }), Is.False);
            run.AddScrap("photo1");
            Assert.That(run.PublishSymbols(new[] { "BUN" }), Is.False);
            run.Witness(stage.FindPost("R3"));
            Assert.That(run.PublishSymbols(Enumerable.Repeat("HAPPY", 31).ToArray()), Is.False);
            Assert.That(run.PublishSymbols(new[] { "missing" }), Is.False);
            Assert.That(run.PublishSymbols(Enumerable.Repeat(symbol, count).ToArray()), Is.True);
            Assert.That(run.Upload.Symbols.Count, Is.EqualTo(count));
            Assert.That(run.PublishSymbols(new[] { "HAPPY" }), Is.False);
            Assert.That(run.Followers, Is.EqualTo(expected));
            Assert.That(run.OpenEvening(), Is.True);
            Assert.That(run.Reply("missing", "HAPPY"), Is.EqualTo(Judgment.None));
            Assert.That(run.Reply("L10", "HAPPY"), Is.EqualTo(Judgment.Super));
            Assert.That(run.Reply("L10", "HAPPY"), Is.EqualTo(Judgment.None));
            Assert.That(run.Complete, Is.True);
            Assert.That(run.Followers, Is.EqualTo(expected + 15));
        }

        [Test]
        public void InvalidContentReportsStageRowAndField()
        {
            var index = StageCatalog.Read<WordIndex>("WordIndex");
            void Reject(Action<StageDefinition> mutate, string field)
            {
                var copy = StageCatalog.Read<StageDefinition>("Demo1");
                mutate(copy);
                var error = Assert.Throws<FormatException>(() => StageValidator.Check(copy, index, path => path != "Media/missing"));
                Assert.That(error.Message, Does.Contain("rain-rabbit").And.Contain(field));
            }

            Reject(s => s.posts[1].id = "", "posts[1].id");
            Reject(s => s.posts[1].id = s.posts[0].id, "posts[1].id");
            Reject(s => s.posts[2].time = "25:07", "posts[2].time");
            Reject(s => s.posts[0].words = s.posts[1].words, "posts[0].words");
            Reject(s => s.letters[0].link = "missing", "letters[0].link");
            Reject(s => s.letters[0].avatar = "missing", "letters[0].avatar");
            Reject(s => s.rules = "unsupported", "rules");
            Reject(s => s.trend.clueIds = null, "trend.clueIds");
            Reject(s => s.trend.accepted = new[] { "Emoji09_Berry" }, "trend.accepted");
            Reject(s => s.trend.clueIds = Array.Empty<string>(), "trend.clueIds");
            Reject(s => s.trend.clueIds[1] = s.trend.clueIds[0], "trend.clueIds[1]");
            Reject(s => s.trend.clueIds[0] = "missing", "trend.clueIds[0]");
            Reject(s => s.letters[0].good = s.letters[0].best, "letters[0].good");
            Reject(s => s.letters[0].best[0] = "missing", "letters[0].best");
            Reject(s => s.letters[0].superReaction.desktopText = " ", "letters[0].superReaction.desktopText");
            Reject(s => s.letters[0].superReaction.media = "missing", "letters[0].superReaction.media");
            Reject(s => s.letters = s.letters.Take(0).ToArray(), "letters");
        }

        [Test]
        public void ValidatorAllowsFourSuperAnswersTextOnlyPostsEmptyLetterMediaAndValidAlternatives()
        {
            var index = StageCatalog.Read<WordIndex>("WordIndex");
            var stage = StageCatalog.Read<StageDefinition>("Demo1");
            stage.letters[0].best = new[] { "HAPPY", "TEAR", "SWEAT", "RAGE" };
            stage.letters[0].good = Array.Empty<string>();
            stage.letters[0].media = "";
            stage.posts[0].media = "";
            stage.posts[0].clues = new[]
            {
                new Clue { id = "txt0", kind = ScrapKind.Text, anchor = ClueAnchor.Auto, words = stage.posts[0].words, polygon = stage.posts[0].polygon }
            };
            stage.trend.clueIds = new[] { "txt0" };
            stage.trend.slots = new[] { ScrapKind.Text };
            if (string.IsNullOrEmpty(stage.trend.resultMedia))
                stage.trend.resultMedia = stage.posts.SelectMany(p => p.clues ?? Array.Empty<Clue>())
                    .First(c => !string.IsNullOrEmpty(c.media)).media;
            stage.trend.alternatives = new[]
            {
                new ClueCombination
                {
                    required = new[] { new ClueGroup { pieceIds = new[] { "txt0" } } }
                }
            };
            Assert.DoesNotThrow(() => StageValidator.Check(stage, index, _ => true));

            stage.trend.alternatives[0].required[0].pieceIds = new[] { "missing" };
            var err = Assert.Throws<FormatException>(() => StageValidator.Check(stage, index, _ => true));
            Assert.That(err.Message, Does.Contain("trend.alternatives[0].required[0].pieceIds[0]"));
        }

        [Test]
        public void ValidatorSupportsNestedCommentsCommentPhotoCluesAndRejectsInvalidDepth()
        {
            var index = StageCatalog.Read<WordIndex>("WordIndex");
            var stage = StageCatalog.Read<StageDefinition>("Demo1");
            var post = stage.posts[0];
            var sampleMedia = stage.posts.SelectMany(p => p.clues ?? Array.Empty<Clue>())
                .First(c => !string.IsNullOrEmpty(c.media)).media;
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
                    id = "cphoto1",
                    kind = ScrapKind.Image,
                    anchor = ClueAnchor.CommentPhoto,
                    commentIndex = 1,
                    polygon = post.polygon
                }
            };
            stage.trend.clueIds = new[] { "cphoto1" };
            stage.trend.slots = new[] { ScrapKind.Image };
            Assert.DoesNotThrow(() => StageValidator.Check(stage, index, _ => true));

            post.comments[2].depth = 3;
            var depthErr = Assert.Throws<FormatException>(() => StageValidator.Check(stage, index, _ => true));
            Assert.That(depthErr.Message, Does.Contain("posts[0].comments[2].depth"));

            post.comments[2].depth = 2;
            post.clues[0].commentIndex = 5;
            var idxErr = Assert.Throws<FormatException>(() => StageValidator.Check(stage, index, _ => true));
            Assert.That(idxErr.Message, Does.Contain("cphoto1.commentIndex"));
        }
    }
}
