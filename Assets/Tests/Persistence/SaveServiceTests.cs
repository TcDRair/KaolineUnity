using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kaoline.Tests
{
    public sealed class SaveServiceTests
    {
        private StageDefinition stage;

        [SetUp]
        public void Load() => stage = CampaignFixture.Create();

        [Test]
        public void ProfileSurvivesEightDaysWithoutChangingCatalogAndLegacySavesKeepDefault()
        {
            var catalog = StageCatalog.Load();
            var first = new GameSession(catalog.Default);
            first.Run.FirstPlay = true;
            first.Run.PlayerNickname = "ㅏㄱ가A9_.-xy";
            first.Run.SeenTutorials.Add("intro");
            string json = SaveService.Encode(first);
            Assert.That(SaveService.TryDecode(json, catalog.Default, out var restored), Is.True);
            var run = restored.Run;
            for (int i = 2; i <= 8; i++) run = new StageRun(catalog.OnDay(i), run);
            Assert.That(run.FirstPlay, Is.True);
            Assert.That(run.SeenTutorials, Does.Contain("intro"));
            Assert.That(run.PlayerNickname, Is.EqualTo(first.Run.PlayerNickname));
            Assert.That(run.Stage.account, Is.Not.EqualTo(run.PlayerAccount));
            var data = JsonUtility.FromJson<StageSaveData>(json);
            data.playerNickname = "<player>";
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), catalog.Default, out _), Is.False);
            data.saveVersion = 6;
            data.playerNickname = null;
            data.seenTutorials = null;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), catalog.Default, out var legacy), Is.True);
            Assert.That(legacy.Run.PlayerAccount, Is.EqualTo(catalog.Default.account));
            Assert.That(legacy.Run.FirstPlay, Is.False);
        }

        [Test]
        public void RecentFacesTrackOnlySubmissionsAndSurviveOldAndNewSaves()
        {
            var catalog = StageCatalog.Load();
            var game = new GameSession(catalog.Default);
            var run = game.Run;
            foreach (var id in run.Stage.trend.clueIds) run.AddScrap(id);
            game.Reader.Draft.Add("RAGE");
            Assert.That(run.RecentFaces, Is.Empty);
            Assert.That(run.PublishSymbols(new[] { "SMIRK" }), Is.False);
            Assert.That(run.RecentFaces, Is.Empty);
            Assert.That(run.PublishSymbols(new[] { "HAPPY", "TEAR", "HAPPY", "Emoji09_Berry" }), Is.True);
            Assert.That(run.RecentFaces, Is.EqualTo(new[] { "HAPPY", "TEAR" }));
            run.OpenEvening();
            Assert.That(run.Reply("L10", "TEAR"), Is.Not.EqualTo(Judgment.None));
            Assert.That(run.Reply("L10", "RAGE"), Is.EqualTo(Judgment.None));
            var expected = new[] { "TEAR", "HAPPY" };
            Assert.That(run.RecentFaces, Is.EqualTo(expected));
            var data = JsonUtility.FromJson<StageSaveData>(SaveService.Encode(game));
            Assert.That(data.recentFaces, Is.EqualTo(expected));
            data.recentFaces = null;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), run.Stage, out var old), Is.True);
            Assert.That(old.Run.RecentFaces, Is.EqualTo(expected));
            var next = new GameSession(catalog.OnDay(2), old.Run);
            Assert.That(SaveService.TryDecode(SaveService.Encode(next), next.Run.Stage, out var saved), Is.True);
            Assert.That(saved.Run.RecentFaces, Is.EqualTo(expected));
            Assert.That(saved.Run.Available(saved.Run.Stage.FindFace("SMIRK")), Is.False);
        }

        [Test]
        public void RecentFacesKeepTenUniqueIdsInReverseInputOrder()
        {
            var day = StageCatalog.Load().Default;
            var ids = day.faces.Where(f => !f.emoji).Take(13).Select(f => f.id).ToArray();
            var run = new StageRun(day);
            run.Witness(new Message { reveals = ids });
            foreach (var id in day.trend.clueIds) run.AddScrap(id);
            Assert.That(run.PublishSymbols(ids), Is.True);
            Assert.That(run.RecentFaces, Is.EqualTo(ids.Reverse().Take(10)));
        }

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
            run.AddScrap("source4");
            run.AddScrap("source1");
            run.PublishSymbols(new[] { "HAPPY" });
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
            session.Run.AddScrap("source4");
            var copy = Restore(session);
            Assert.That(copy.Run.Scraps.State, Is.EqualTo(ScrapState.Partial));
            Assert.That(copy.Run.AddScrap("source1"), Is.EqualTo(Connection.Found));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void VariableScrapsSurviveEveryPhase(int count)
        {
            var clues = new[] { "source1", "source4", "source3" }.Take(count).ToArray();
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
            Assert.That(session.Run.AddScrap("source2"), Is.EqualTo(Connection.Miss));
            session = Restore(session);
            Assert.That(session.Run.Scraps.State, Is.EqualTo(ScrapState.Miss));
            Assert.That(session.Run.RemoveScrap(count), Is.True);
            Assert.That(session.Run.AddScrap(order[count - 1]), Is.EqualTo(Connection.Found));
            Assert.That(session.Run.Followers, Is.Zero);
            Assert.That(session.Run.Suspicion, Is.Zero);
            session.Reader.Draft.Add("HAPPY");
            session.Reader.Navigate(Page.Draft);
            session = Restore(session);
            Assert.That(session.Reader.Draft, Is.EqualTo(new[] { "HAPPY" }));
            Assert.That(session.Run.PublishSymbols(session.Reader.Draft), Is.True);
            var copy = Restore(session).Run;
            Assert.That(copy.Upload.Sources.Select(p => p.id), Is.EqualTo(order));
            Assert.That(copy.Upload.Media, Is.EqualTo(stage.FindPost("source1").media));
            Assert.That(copy.CanOpenEvening, Is.True);
            Assert.That(copy.PublishSymbols(new string[0]), Is.False);
            Assert.That(copy.Followers, Is.EqualTo(session.Run.Followers));
        }

        [Test]
        public void PreviousManualEveningSaveKeepsItsPair()
        {
            var session = new GameSession(stage);
            session.Run.AddScrap("source4");
            session.Run.AddScrap("source1");
            var data = JsonUtility.FromJson<StageSaveData>(SaveService.Encode(session));
            data.saveVersion = 2;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), stage, out _), Is.False);
            data.saveVersion = 5;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), stage, out var copy), Is.True);
            Assert.That(copy.Run.HasDraft, Is.True);
            Assert.That(copy.Run.Scraps.Items[0].id, Is.EqualTo("source4"));
        }

        [Test]
        public void UnsupportedLegacyDaysAreRejectedAndCurrentProgressClampsBeforeLastReply()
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
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(partial), stage, out _), Is.False);
            partial.saveVersion = 5;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(partial), stage, out var resumed), Is.True);
            var last = stage.letters.Last();
            resumed.Run.Reply(last.id, last.best[0]);
            Assert.That(resumed.Run.Suspicion, Is.EqualTo(95));
            Assert.That(Restore(resumed).Run.ResolveNight(catalog), Is.EqualTo(NightOutcome.Special));

            var complete = JsonUtility.FromJson<StageSaveData>(SaveService.Encode(resumed));
            complete.saveVersion = 3;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(complete), stage, out _), Is.False);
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
            data.scraps = new[] { "source4", "source1", "source3" };
            Reject();
            data.scraps = new[] { "source4", "source4" };
            Reject();
            data.scraps = new[] { "missing" };
            Reject();
            data.scraps = new[] { "source4", "source1" };
            data.published = data.evening = true;
            data.comments = new[] { "fan1", "fan1" };
            data.replies = new[] { "HAPPY", "HAPPY" };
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
