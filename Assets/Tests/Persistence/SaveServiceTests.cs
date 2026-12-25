using NUnit.Framework;
using UnityEngine;

namespace Kaoline.Tests
{
    public sealed class SaveServiceTests
    {
        private StageDefinition stage;

        [SetUp]
        public void Load() => stage = StageDefinition.Load();

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void ReplayPreservesSubmittedDecisionsAndOrder(int count)
        {
            var session = new GameSession(stage);
            var run = session.Run;
            run.SelectFirst("PT104");
            run.AttachScrap("PT101");
            run.PublishSymbols(new[] { "LOVE" });
            run.OpenEvening();
            session.Reader.Navigate(Page.Letter);
            for (int i = 0; i < count; i++)
            {
                var letter = stage.letters[stage.letters.Length - 1 - i];
                run.Reply(letter.id, letter.best[0]);
            }
            var copy = Restore(session).Run;
            Assert.That(copy.ReplyOrder, Is.EqualTo(run.ReplyOrder));
            Assert.That(copy.Answered, Is.EqualTo(count));
            Assert.That(copy.Complete, Is.EqualTo(count == stage.letters.Length));
            Assert.That(copy.Followers, Is.EqualTo(run.Followers));
            Assert.That(copy.Suspicion, Is.EqualTo(run.Suspicion));
            foreach (var id in copy.ReplyOrder) Assert.That(copy.Result(id), Is.EqualTo(run.Result(id)));
        }

        [Test]
        public void PartialSelectionSurvivesLoad()
        {
            var session = new GameSession(stage);
            session.Run.SelectFirst("PT104");
            var copy = Restore(session);
            Assert.That(copy.Run.Scraps.State, Is.EqualTo(ScrapState.Partial));
            Assert.That(copy.Run.AttachScrap("PT101"), Is.EqualTo(Connection.Found));
        }

        [Test]
        public void InvalidSavesNeverReturnAPartialSession()
        {
            var session = new GameSession(stage);
            var data = JsonUtility.FromJson<StageSaveData>(SaveService.Encode(session));
            void Reject()
            {
                Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), stage, out var copy), Is.False);
                Assert.That(copy, Is.Null);
            }
            data.saveVersion = int.MaxValue;
            Reject();
            data.saveVersion = 0;
            data.first = "PT104";
            data.second = "PT101";
            data.missed = "PT103";
            Reject();
            data.missed = "";
            data.published = data.evening = true;
            data.comments = new[] { "F101", "F101" };
            data.replies = new[] { "LOVE", "LOVE" };
            Reject();
            Assert.That(SaveService.TryDecode("{", stage, out _), Is.False);
        }

        private GameSession Restore(GameSession session)
        {
            Assert.That(SaveService.TryDecode(SaveService.Encode(session), stage, out var copy), Is.True);
            return copy;
        }
    }
}
