using System.Linq;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageRunTests
    {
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
