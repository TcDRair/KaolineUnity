using System.Linq;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageRunTests
    {
        [TestCase(1, 49, 115, "Standard")]
        [TestCase(1, 50, 115, "Special")]
        [TestCase(1, 99, 115, "Special")]
        [TestCase(1, 100, 115, "Bad")]
        [TestCase(20, 100, 115, "Bad")]
        [TestCase(20, 99, 115, "Good")]
        [TestCase(20, 50, 116, "Normal")]
        [TestCase(20, 0, 0, "Unrated")]
        public void NightResolvesOnlyAfterTheLastReply(int day, int suspicion, int goal, string expected)
        {
            var catalog = StageCatalog.Load();
            catalog.followerGoal = goal;
            var stage = catalog.Default;
            stage.day = day;
            stage.rewards.upload.suspicion = suspicion;
            stage.rewards.superReply.suspicion = 0;
            var run = new StageRun(stage);
            foreach (var id in stage.trend.clueIds) run.AddScrap(id);
            run.PublishSymbols(new string[0]);
            run.OpenEvening();
            foreach (var letter in stage.letters)
            {
                Assert.That(run.ResolveNight(catalog), Is.EqualTo(NightOutcome.InProgress));
                run.Reply(letter.id, letter.best[0]);
            }
            Assert.That(run.Suspicion, Is.EqualTo(suspicion));
            Assert.That(run.Followers, Is.EqualTo(115));
            Assert.That(run.ResolveNight(catalog).ToString(), Is.EqualTo(expected));
        }

        [TestCase(105, 100, 95)]
        [TestCase(2, 2, 0)]
        [TestCase(-5, 0, 0)]
        public void SuspicionIsBoundedAfterEveryDecision(int initial, int published, int afterReply)
        {
            var stage = StageDefinition.Load();
            stage.rewards.upload.suspicion = initial;
            var run = new StageRun(stage);
            foreach (var clue in stage.trend.clueIds) run.AddScrap(clue);
            run.PublishSymbols(new string[0]);
            Assert.That(run.Suspicion, Is.EqualTo(published));
            run.OpenEvening();
            var letter = stage.letters[0];
            run.Reply(letter.id, letter.best[0]);
            Assert.That(run.Suspicion, Is.EqualTo(afterReply));
            Assert.That(run.ReplyChange(letter.id).OldSuspicion, Is.EqualTo(published));
            Assert.That(run.ReplyChange(letter.id).Suspicion, Is.EqualTo(afterReply));
        }

        [TestCase("PT101", 1, "PT101", ScrapState.Matched)]
        [TestCase("PT101", 2, "PT104", ScrapState.Matched)]
        [TestCase("PT103", 1, "PT103", ScrapState.Miss)]
        [TestCase("PT103", 2, "PT104", ScrapState.Miss)]
        public void RemovingEitherSlotPreservesOnlyTheOther(string second, int slot, string kept, ScrapState state)
        {
            var run = new StageRun(StageDefinition.Load());
            Assert.That(run.Scraps.State, Is.EqualTo(ScrapState.Empty));
            Assert.That(run.AddScrap("PT104"), Is.EqualTo(Connection.Partial));
            Assert.That(run.AddScrap("PT104"), Is.EqualTo(Connection.Invalid));
            run.AddScrap(second);
            Assert.That(run.Scraps.State, Is.EqualTo(state));
            Assert.That(run.AddScrap("PT106"), Is.EqualTo(Connection.Invalid));
            Assert.That(run.RemoveScrap(slot), Is.True);
            Assert.That(run.Scraps.Items[0].id, Is.EqualTo(kept));
            Assert.That(run.Scraps.State, Is.EqualTo(ScrapState.Partial));
            Assert.That(run.HasDraft, Is.False);
            Assert.That(run.RemoveScrap(2), Is.False);
            Assert.That(run.RemoveScrap(1), Is.True);
            Assert.That(run.Scraps.State, Is.EqualTo(ScrapState.Empty));
        }

        [Test]
        public void PublishedScrapsCannotChange()
        {
            var run = new StageRun(StageDefinition.Load());
            run.AddScrap("PT101");
            Assert.That(run.AddScrap("PT104"), Is.EqualTo(Connection.Found));
            Assert.That(run.PublishSymbols(new string[0]), Is.True);
            Assert.That(run.RemoveScrap(1), Is.False);
            Assert.That(run.AddScrap("PT103"), Is.EqualTo(Connection.Invalid));
        }

        [Test]
        public void UploadedPostOwnsConversationAndRetainsItsContent()
        {
            var run = new StageRun(StageDefinition.Load());
            Assert.That(run.Reply("F101", "LOVE"), Is.EqualTo(Judgment.None));
            run.Connect("PT104", "PT101");
            var symbols = new[] { "LOVE", "PUDDING", "LOVE" };
            Assert.That(run.PublishSymbols(symbols), Is.True);
            symbols[0] = "COLD";
            var post = run.Upload;
            Assert.That(post.Body, Is.EqualTo(run.Stage.trend.title));
            Assert.That(post.Symbols.Select(x => x.id), Is.EqualTo(new[] { "LOVE", "PUDDING", "LOVE" }));
            Assert.That(post.Sources.Select(x => x.id), Is.EqualTo(new[] { "PT104", "PT101" }));
            Assert.That(post.Media, Is.EqualTo("T101"));
            Assert.That(run.Followers, Is.EqualTo(60));
            Assert.That(run.OpenEvening(), Is.True);
            Assert.That(run.OpenEvening(), Is.False);
            Assert.That(post.Comments[0].link, Is.EqualTo("PT102"));
            foreach (var comment in post.Comments.Reverse())
            {
                Assert.That(run.Reply(comment.id, comment.best.Last()), Is.EqualTo(Judgment.Super));
                Assert.That(run.Reply(comment.id, "COLD"), Is.EqualTo(Judgment.None));
                Assert.That(run.Upload, Is.SameAs(post));
            }
            Assert.That(run.Answered, Is.EqualTo(5));
            Assert.That(run.Followers, Is.EqualTo(135));
        }

        [Test]
        public void EachCommentScoresAllFacesOnce()
        {
            var stage = StageDefinition.Load();
            foreach (var comment in stage.letters)
            foreach (var face in stage.faces)
            {
                var run = new StageRun(stage);
                run.Connect("PT101", "PT104");
                run.PublishSymbols(new string[0]);
                run.OpenEvening();
                var expected = face.emoji ? Judgment.None : comment.best.Contains(face.id) ? Judgment.Super :
                    comment.good.Contains(face.id) ? Judgment.Good : Judgment.Wrong;
                Assert.That(run.Reply(comment.id, face.id), Is.EqualTo(expected));
                Assert.That(run.Result(comment.id).grade, Is.EqualTo(expected));
                Assert.That(run.Reply(comment.id, face.id), Is.EqualTo(Judgment.None));
                Assert.That(run.Answered, Is.EqualTo(face.emoji ? 0 : 1));
            }
        }
    }
}
