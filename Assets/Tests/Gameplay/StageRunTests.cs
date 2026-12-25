using System.Linq;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageRunTests
    {
        [TestCase("PT101", 1, "PT101", ScrapState.Matched)]
        [TestCase("PT101", 2, "PT104", ScrapState.Matched)]
        [TestCase("PT103", 1, "PT103", ScrapState.Miss)]
        [TestCase("PT103", 2, "PT104", ScrapState.Miss)]
        public void RemovingEitherSlotPreservesOnlyTheOther(string second, int slot, string kept, ScrapState state)
        {
            var run = new StageRun(StageDefinition.Load());
            Assert.That(run.Scraps.State, Is.EqualTo(ScrapState.Empty));
            Assert.That(run.SelectFirst("PT104"), Is.True);
            Assert.That(run.AttachScrap("PT104"), Is.EqualTo(Connection.Invalid));
            Assert.That(run.SelectFirst(second), Is.False);
            run.AttachScrap(second);
            Assert.That(run.Scraps.State, Is.EqualTo(state));
            Assert.That(run.AttachScrap("PT106"), Is.EqualTo(Connection.Invalid));
            Assert.That(run.RemoveScrap(slot), Is.True);
            Assert.That(run.Scraps.First.id, Is.EqualTo(kept));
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
            run.SelectFirst("PT101");
            Assert.That(run.AttachScrap("PT104"), Is.EqualTo(Connection.Found));
            Assert.That(run.PublishSymbols(new string[0]), Is.True);
            Assert.That(run.RemoveScrap(1), Is.False);
            Assert.That(run.AttachScrap("PT103"), Is.EqualTo(Connection.Invalid));
            Assert.That(run.SelectFirst("PT103"), Is.False);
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
