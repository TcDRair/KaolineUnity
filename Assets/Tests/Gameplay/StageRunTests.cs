using System.Linq;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageRunTests
    {
        [Test]
        public void DiscoveryReportsOnlyNewLockedFacesAndNeverReplaysRestoredOnes()
        {
            var stage = StageDefinition.Load();
            var post = stage.FindPost("R3");
            post.reveals = new[] { "HAPPY", "Emoji09_Berry", "BUN", "BUN", "unknown", "JOY" };
            var run = new StageRun(stage);
            int events = 0;
            run.Discovered += (message, faces) =>
            {
                events++;
                Assert.That(message, Is.SameAs(post));
                CollectionAssert.AreEqual(new[] { "BUN", "JOY" }, faces.Select(f => f.id));
            };
            Assert.That(run.Witness(post).Count, Is.EqualTo(2));
            Assert.That(run.Witness(post), Is.Empty);
            var restored = new StageRun(stage);
            restored.Discovered += (_, _) => events++;
            Assert.That(restored.RestoreWitnesses(run.Witnessed.ToArray(), false), Is.True);
            Assert.That(restored.Witness(post), Is.Empty);
            var next = new StageRun(stage, run);
            Assert.That(next.Witness(post), Is.Empty);
            Assert.That(events, Is.EqualTo(1));
        }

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
            var stage = CampaignFixture.Create();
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
            var stage = CampaignFixture.Create();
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

        [TestCase("source1", 1, "source1", ScrapState.Matched)]
        [TestCase("source1", 2, "source4", ScrapState.Matched)]
        [TestCase("source3", 1, "source3", ScrapState.Miss)]
        [TestCase("source3", 2, "source4", ScrapState.Miss)]
        public void RemovingEitherSlotPreservesOnlyTheOther(string second, int slot, string kept, ScrapState state)
        {
            var run = new StageRun(CampaignFixture.Create());
            Assert.That(run.Scraps.State, Is.EqualTo(ScrapState.Empty));
            Assert.That(run.AddScrap("source4"), Is.EqualTo(Connection.Partial));
            Assert.That(run.AddScrap("source4"), Is.EqualTo(Connection.Invalid));
            run.AddScrap(second);
            Assert.That(run.Scraps.State, Is.EqualTo(state));
            Assert.That(run.AddScrap("source6"), Is.EqualTo(Connection.Invalid));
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
            var run = new StageRun(CampaignFixture.Create());
            run.AddScrap("source1");
            Assert.That(run.AddScrap("source4"), Is.EqualTo(Connection.Found));
            Assert.That(run.PublishSymbols(new string[0]), Is.True);
            Assert.That(run.RemoveScrap(1), Is.False);
            Assert.That(run.AddScrap("source3"), Is.EqualTo(Connection.Invalid));
        }

        [Test]
        public void EmojiNeverChangesUploadScoreEvenIfConfiguredAsBonus()
        {
            var stage = CampaignFixture.Create();
            const string berry = "Emoji09_Berry";
            stage.trend.accepted = new[] { berry, "HAPPY" };
            ScoreChange Publish(params string[] ids)
            {
                var run = new StageRun(stage);
                run.Connect("source4", "source1");
                Assert.That(run.PublishSymbols(ids), Is.True);
                return run.UploadChange;
            }
            Assert.That(Publish(berry, berry), Is.EqualTo(Publish()));
            var happy = Publish("HAPPY");
            Assert.That(happy.Bonus, Is.Positive);
            Assert.That(Publish(berry, "HAPPY"), Is.EqualTo(happy));
        }

        [Test]
        public void UploadedPostOwnsConversationAndRetainsItsContent()
        {
            var run = new StageRun(CampaignFixture.Create());
            Assert.That(run.Reply("fan1", "HAPPY"), Is.EqualTo(Judgment.None));
            run.Connect("source4", "source1");
            var symbols = new[] { "HAPPY", "Emoji09_Berry", "HAPPY" };
            Assert.That(run.PublishSymbols(symbols), Is.True);
            symbols[0] = "TEAR";
            var post = run.Upload;
            Assert.That(post.Body, Is.EqualTo(run.Stage.trend.title));
            Assert.That(post.Symbols.Select(x => x.id), Is.EqualTo(new[] { "HAPPY", "Emoji09_Berry", "HAPPY" }));
            Assert.That(post.Sources.Select(x => x.id), Is.EqualTo(new[] { "source4", "source1" }));
            Assert.That(post.Media, Is.EqualTo("Prototype0"));
            Assert.That(run.Followers, Is.EqualTo(60));
            Assert.That(run.OpenEvening(), Is.True);
            Assert.That(run.OpenEvening(), Is.False);
            Assert.That(post.Comments[0].link, Is.EqualTo("source2"));
            foreach (var comment in post.Comments.Reverse())
            {
                Assert.That(run.Reply(comment.id, comment.best.Last()), Is.EqualTo(Judgment.Super));
                Assert.That(run.Reply(comment.id, "TEAR"), Is.EqualTo(Judgment.None));
                Assert.That(run.Upload, Is.SameAs(post));
            }
            Assert.That(run.Answered, Is.EqualTo(5));
            Assert.That(run.Followers, Is.EqualTo(135));
        }

        [Test]
        public void EachCommentScoresAllFacesOnce()
        {
            var stage = CampaignFixture.Create();
            foreach (var comment in stage.letters)
            foreach (var face in stage.faces)
            {
                var run = new StageRun(stage);
                run.Connect("source1", "source4");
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
