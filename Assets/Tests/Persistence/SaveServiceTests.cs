using System.Linq;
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
            run.AddScrap("PT104");
            run.AddScrap("PT101");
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
            session.Run.AddScrap("PT104");
            var copy = Restore(session);
            Assert.That(copy.Run.Scraps.State, Is.EqualTo(ScrapState.Partial));
            Assert.That(copy.Run.AddScrap("PT101"), Is.EqualTo(Connection.Found));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void VariableScrapsSurviveEveryPhase(int count)
        {
            var clues = new[] { "PT101", "PT104", "PT103" }.Take(count).ToArray();
            stage.trend.clueIds = clues;
            var session = new GameSession(stage);
            var order = clues.Reverse().ToArray();
            for (int i = 0; i < count - 1; i++)
            {
                Assert.That(session.Run.AddScrap(order[i]), Is.EqualTo(Connection.Partial));
                session = Restore(session);
                Assert.That(session.Run.Scraps.Items.Select(p => p.id), Is.EqualTo(order.Take(i + 1)));
                Assert.That(session.Run.HasDraft, Is.False);
            }
            Assert.That(session.Run.AddScrap("PT102"), Is.EqualTo(Connection.Miss));
            session = Restore(session);
            Assert.That(session.Run.Scraps.State, Is.EqualTo(ScrapState.Miss));
            Assert.That(session.Run.RemoveScrap(count), Is.True);
            Assert.That(session.Run.AddScrap(order[count - 1]), Is.EqualTo(Connection.Found));
            Assert.That(session.Run.Followers, Is.Zero);
            Assert.That(session.Run.Suspicion, Is.Zero);
            session.Reader.Draft.Add("LOVE");
            session.Reader.Navigate(Page.Draft);
            session = Restore(session);
            Assert.That(session.Reader.Draft, Is.EqualTo(new[] { "LOVE" }));
            Assert.That(session.Run.PublishSymbols(session.Reader.Draft), Is.True);
            var copy = Restore(session).Run;
            Assert.That(copy.Upload.Sources.Select(p => p.id), Is.EqualTo(order));
            Assert.That(copy.Upload.Media, Is.EqualTo(stage.FindPost("PT101").media));
            Assert.That(copy.CanOpenEvening, Is.True);
            Assert.That(copy.PublishSymbols(new string[0]), Is.False);
            Assert.That(copy.Followers, Is.EqualTo(session.Run.Followers));
        }

        [Test]
        public void PreviousManualEveningSaveKeepsItsPair()
        {
            var data = SaveService.Encode(new GameSession(stage));
            data = data.Replace($"\"saveVersion\":{SaveService.FormatVersion}", "\"saveVersion\":2")
                .Replace("\"scraps\":[]", "\"first\":\"PT104\",\"second\":\"PT101\"");
            Assert.That(SaveService.TryDecode(data, stage, out var copy), Is.True);
            Assert.That(copy.Run.HasDraft, Is.True);
            Assert.That(copy.Run.Scraps.Items[0].id, Is.EqualTo("PT104"));
        }

        [Test]
        public void CompletedLegacyDayKeepsItsEndingButNewProgressClampsBeforeLastReply()
        {
            var catalog = StageCatalog.Load();
            stage.rewards.upload.suspicion = 85;
            var session = new GameSession(stage);
            var run = session.Run;
            foreach (var id in stage.trend.clueIds) run.AddScrap(id);
            run.PublishSymbols(new string[0]);
            run.OpenEvening();
            foreach (var letter in stage.letters.Take(4))
            {
                var miss = stage.faces.First(f => !f.emoji && !letter.best.Contains(f.id) && !letter.good.Contains(f.id));
                run.Reply(letter.id, miss.id);
            }
            Assert.That(run.Suspicion, Is.EqualTo(100));
            var partial = JsonUtility.FromJson<StageSaveData>(SaveService.Encode(session));
            partial.saveVersion = 3;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(partial), stage, out var resumed), Is.True);
            var last = stage.letters.Last();
            resumed.Run.Reply(last.id, last.best[0]);
            Assert.That(resumed.Run.Suspicion, Is.EqualTo(95));
            Assert.That(Restore(resumed).Run.ResolveNight(catalog), Is.EqualTo(NightOutcome.Special));

            var complete = JsonUtility.FromJson<StageSaveData>(SaveService.Encode(resumed));
            complete.saveVersion = 3;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(complete), stage, out var historical), Is.True);
            Assert.That(historical.Run.Suspicion, Is.EqualTo(100));
            Assert.That(Restore(historical).Run.ResolveNight(catalog), Is.EqualTo(NightOutcome.Bad));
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
            int current = data.saveVersion;
            data.saveVersion = int.MaxValue;
            Reject();
            data.saveVersion = 0;
            Reject();
            data.saveVersion = 1;
            Reject();
            data.saveVersion = current;
            data.scraps = new[] { "PT104", "PT101", "PT103" };
            Reject();
            data.scraps = new[] { "PT104", "PT104" };
            Reject();
            data.scraps = new[] { "missing" };
            Reject();
            data.scraps = new[] { "PT104", "PT101" };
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
