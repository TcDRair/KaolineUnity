using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kaoline.Tests
{
    public sealed class SpecialRouteTests
    {
        private StageDefinition stage;
        private StageRun previous;

        [SetUp]
        public void SetUp()
        {
            stage = CampaignFixture.Create();
            stage.day = 2;
            stage.conspiracy = new Trend
            {
                title = "테스트 음모론", clueIds = new[] { "source3", "source5" }, accepted = new[] { "HAPPY" },
                response = stage.trend.response, responseWords = stage.trend.responseWords
            };
        }

        private GameSession Start(int suspicion)
        {
            var first = CampaignFixture.Create();
            first.rewards.upload.suspicion = suspicion;
            first.rewards.superReply.suspicion = 0;
            previous = new StageRun(first);
            foreach (var id in first.trend.clueIds) previous.AddScrap(id);
            previous.PublishSymbols(Array.Empty<string>());
            previous.OpenEvening();
            foreach (var letter in first.letters) previous.Reply(letter.id, letter.best[0]);
            return new GameSession(stage, previous);
        }

        private StageRun Restore(GameSession session)
        {
            var json = SaveService.Encode(session);
            Assert.That(SaveService.TryDecode(json, stage, out var restored, previous), Is.True);
            return restored.Run;
        }

        private string Miss(Letter letter) => stage.faces.First(face => !face.emoji &&
            !letter.best.Contains(face.id) && !letter.good.Contains(face.id)).id;

        [TestCase(69, false)]
        [TestCase(70, true)]
        public void TrendReturnIsImmediateAndReplays(int start, bool special)
        {
            var session = Start(start);
            var run = session.Run;
            foreach (var id in stage.trend.clueIds) run.AddScrap(id);
            run.PublishSymbols(Array.Empty<string>());
            Assert.That(run.Suspicion, Is.EqualTo(start - 20));
            Assert.That(run.SpecialRoute, Is.EqualTo(special));
            Assert.That(Restore(session).SpecialRoute, Is.EqualTo(special));
        }

        [Test]
        public void ConspiracyUsesItsOwnSourcesBonusAndNightPenalty()
        {
            var session = Start(50);
            var run = session.Run;
            foreach (var id in stage.conspiracy.clueIds.Reverse()) run.AddScrap(id);
            Assert.That(run.Scraps.MatchedConspiracy, Is.True);
            run.RemoveScrap(1);
            Assert.That(run.Scraps.MatchedConspiracy, Is.False);
            run.AddScrap("source5");
            run.PublishSymbols(new[] { "HAPPY", "HAPPY" });
            run = Restore(session);
            Assert.That(run.Upload.Body, Is.EqualTo(stage.conspiracy.title));
            Assert.That(run.Upload.Media, Is.EqualTo(stage.FindPost("source3").media));
            Assert.That(run.Followers, Is.EqualTo(previous.Followers + 120));
            run.OpenEvening();
            run.Reply(stage.letters[0].id, Miss(stage.letters[0]));
            Assert.That(run.Followers, Is.EqualTo(previous.Followers + 137));
            Assert.That(run.Suspicion, Is.EqualTo(80));
        }

        [Test]
        public void ReturnAfterReplyPersistsWhenSuspicionRisesAgain()
        {
            var session = Start(74);
            var run = session.Run;
            foreach (var id in stage.trend.clueIds) run.AddScrap(id);
            run.PublishSymbols(Array.Empty<string>());
            run.OpenEvening();
            var first = stage.letters[0];
            run.Reply(first.id, first.best[0]);
            run = Restore(session);
            Assert.That(run.Suspicion, Is.EqualTo(49));
            var before = run.Followers;
            run.Reply(stage.letters[1].id, Miss(stage.letters[1]));
            Assert.That(run.Followers, Is.EqualTo(before - 8));
            Assert.That(run.Suspicion, Is.EqualTo(54));
            Assert.That(run.SpecialRoute, Is.False);
        }

        [Test]
        public void OldSaveRetainsOriginalScoringOnResave()
        {
            var session = Start(50);
            foreach (var id in stage.trend.clueIds) session.Run.AddScrap(id);
            session.Run.PublishSymbols(Array.Empty<string>());
            var data = JsonUtility.FromJson<StageSaveData>(SaveService.Encode(session));
            data.saveVersion = 4;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), stage, out _, previous), Is.False);
            data.saveVersion = 5;
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), stage, out var old, previous), Is.True);
            Assert.That(Restore(old).Suspicion, Is.EqualTo(30));
        }

        [Test]
        public void StageOverrideAndBonusUseTheMatchedTopic()
        {
            stage.overrideSpecialRewards = true;
            stage.specialRewards = new SpecialRewards { bonus = 11,
                conspiracyUpload = new Delta { followers = 77, suspicion = 2 } };
            var run = Start(60).Run;
            foreach (var clue in stage.conspiracy.clueIds) run.AddScrap(clue);
            run.PublishSymbols(new[] { "Emoji09_Berry" });
            Assert.That(run.Followers - previous.Followers, Is.EqualTo(77));
            Assert.That(run.Suspicion, Is.EqualTo(62));
        }

        [Test]
        public void NormalRouteRejectsAlternate()
        {
            var run = Start(49).Run;
            foreach (var id in stage.conspiracy.clueIds) run.AddScrap(id);
            Assert.That(run.Scraps.State, Is.EqualTo(ScrapState.Miss));
        }

        [Test]
        public void RejectAmbiguousMissingOrUnequalClues()
        {
            var words = StageCatalog.Read<WordIndex>("WordIndex");
            void Check() => StageValidator.Check(stage, words, _ => true);
            Check();
            foreach (var ids in new[] { stage.trend.clueIds.Reverse().ToArray(),
                         new[] { "missing", "source1" }, new[] { "source3" } })
            {
                stage.conspiracy.clueIds = ids;
                StringAssert.Contains("conspiracy.clueIds", Assert.Throws<FormatException>(Check).Message);
            }
        }

        [Test]
        public void AssetCopyPreservesCampaignAndBindsMediaWithoutLeaking()
        {
            var asset = ScriptableObject.CreateInstance<StageAsset>();
            try
            {
                asset.stage = CampaignFixture.Create();
                var key = asset.stage.posts[0].media;
                asset.media = new[] { new StageAsset.MediaBinding { key = key, image = Texture2D.whiteTexture } };
                var copy = asset.CreateDefinition();
                var catalog = StageCatalog.Load();
                catalog.Initialize(new[] { copy });
                Assert.That(copy.HasConspiracy, Is.False);
                CollectionAssert.AreEqual(asset.stage.trend.clueIds, copy.trend.clueIds);
                var art = new StageArt();
                art.Bind(copy);
                Assert.That(art.Load("Media/" + key), Is.SameAs(Texture2D.whiteTexture));
                art.Bind(asset.stage);
                Assert.That(art.Load("Media/" + key), Is.Not.SameAs(Texture2D.whiteTexture));
            }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
        }
    }
}
