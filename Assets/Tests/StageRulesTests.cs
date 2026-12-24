using System;
using System.Linq;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageRulesTests
    {
        private PuddingStage original, pilot;

        [SetUp]
        public void LoadStages()
        {
            var catalog = StageCatalog.Load();
            original = catalog.Default;
            pilot = catalog.Find("pudding-pilot");
            Assert.That(original.id, Is.EqualTo("pudding-original"));
            Assert.That(pilot, Is.Not.Null);
        }

        [Test]
        public void EveryOrderedPairUsesItsStageRules()
        {
            foreach (var stage in new[] { original, pilot })
            {
                int checkedPairs = 0, found = 0;
                foreach (var a in stage.posts)
                foreach (var b in stage.posts)
                {
                    var run = new PuddingRun(stage);
                    Connection expected = Connection.Miss;
                    if (a == b) expected = Connection.Invalid;
                    else if (stage == original)
                    {
                        if (a.id == "T106" && b.id == "T104") expected = Connection.Found;
                        if (a.id == "T106" && b.id == "T105") expected = Connection.Near;
                    }
                    else if ((a.id == "PT101" && b.id == "PT104") || (a.id == "PT104" && b.id == "PT101"))
                        expected = Connection.Found;

                    Assert.That(run.Connect(a.id, b.id), Is.EqualTo(expected), $"{stage.id} {a.id} {b.id}");
                    Assert.That(run.HasDraft, Is.EqualTo(expected == Connection.Found));
                    Assert.That((run.Followers, run.Suspicion), Is.EqualTo((0, 0)));
                    if (a != b) checkedPairs++;
                    if (run.HasDraft) found++;
                }
                Assert.That(checkedPairs, Is.EqualTo(90));
                Assert.That(found, Is.EqualTo(stage == original ? 1 : 2));
                Assert.That(new PuddingRun(stage).Connect(stage.posts[0].id, "missing"), Is.EqualTo(Connection.Invalid));
            }
        }

        [Test]
        public void OriginalRetainsAll121UploadAndLetterOutcomes()
        {
            var choices = original.faces.Select(face => face.id).Append(null).ToArray();
            string[] accepted = { "CHEER", "JOIN", "LOVE", "SMILE" };
            int combinations = 0;
            foreach (string upload in choices)
            foreach (string reply in choices)
            {
                var run = new PuddingRun(original);
                run.Connect("T106", "T104");
                bool hit = accepted.Contains(upload);
                if (upload != null)
                    Assert.That(run.Publish(upload), Is.EqualTo(hit ? Judgment.Good : Judgment.Wrong));
                Assert.That(run.OpenEvening(true), Is.True);
                var verdict = reply == null ? Judgment.Skipped : reply == "COMFORT" ? Judgment.Super :
                    reply == "SAD" ? Judgment.Good : Judgment.Wrong;
                if (reply == null) Assert.That(run.SkipLetter(), Is.True);
                else Assert.That(run.Reply(reply), Is.EqualTo(verdict));
                int delta = reply == null ? 0 : reply == "COMFORT" ? 70 : reply == "SAD" ? 35 : -30;
                int suspicion = (upload != null && !hit ? 12 : 0) + (verdict == Judgment.Wrong ? 8 : 0);
                Assert.That(run.Followers, Is.EqualTo(Math.Max(0, (hit ? 650 : 0) + delta)));
                Assert.That(run.Suspicion, Is.EqualTo(suspicion));
                Assert.That(run.Complete, Is.True);
                combinations++;
            }
            Assert.That(combinations, Is.EqualTo(121));
        }

        [TestCase(0, "SMILE", 40)]
        [TestCase(1, "SMILE", 40)]
        [TestCase(1, "LOVE", 60)]
        [TestCase(30, "PUDDING", 60)]
        public void PilotRequiresOneUploadAndPaysAtMostOneBonus(int count, string symbol, int expected)
        {
            var run = new PuddingRun(pilot);
            Assert.That(run.OpenEvening(true), Is.False);
            run.Connect("PT101", "PT105");
            Assert.That(run.Publish("LOVE"), Is.EqualTo(Judgment.None));
            run.Connect("PT104", "PT101");
            Assert.That(run.PublishSymbols(Enumerable.Repeat("LOVE", 31).ToArray()), Is.EqualTo(Judgment.None));
            Assert.That(run.Publish("missing"), Is.EqualTo(Judgment.None));
            Assert.That(run.PublishSymbols(Enumerable.Repeat(symbol, count).ToArray()), Is.EqualTo(Judgment.Good));
            Assert.That(run.Published.Count, Is.EqualTo(count));
            Assert.That(run.Publish("LOVE"), Is.EqualTo(Judgment.None));
            Assert.That(run.Followers, Is.EqualTo(expected));
            Assert.That(run.OpenEvening(false), Is.True);
            Assert.That(run.SkipLetter(), Is.False);
            Assert.That(run.Reply("missing", "LOVE"), Is.EqualTo(Judgment.None));
            Assert.That(run.Reply("F101", "PUDDING"), Is.EqualTo(Judgment.None));
            Assert.That(run.Reply("F101", "COLD"), Is.EqualTo(Judgment.Wrong));
            Assert.That(run.Reply("F101", "LOVE"), Is.EqualTo(Judgment.None));
            Assert.That((run.Followers, run.Suspicion), Is.EqualTo((expected - 8, 5)));
            Assert.That(run.Reply("F102", "SMILE"), Is.EqualTo(Judgment.Good));
            Assert.That((run.Followers, run.Suspicion), Is.EqualTo((expected, 3)));
            Assert.That(run.Reply("F105", "LOVE"), Is.EqualTo(Judgment.Super));
            Assert.That((run.Followers, run.Suspicion), Is.EqualTo((expected + 15, 0)));
            run.Reply("F104", "CHEER");
            Assert.That(run.Complete, Is.False);
            run.Reply("F103", "LAUGH");
            Assert.That(run.Complete, Is.True);
            Assert.That(run.Followers, Is.EqualTo(expected + 45));
        }

        [Test]
        public void InvalidContentReportsStageRowAndField()
        {
            var index = StageCatalog.Read<WordIndex>("WordIndex");
            void Reject(Action<PuddingStage> mutate, string field)
            {
                var copy = StageCatalog.Read<PuddingStage>("PuddingPilot");
                mutate(copy);
                var error = Assert.Throws<FormatException>(() => StageValidator.Check(copy, index, path => path != "Media/missing"));
                Assert.That(error.Message, Does.Contain("pudding-pilot").And.Contain(field));
            }

            Reject(s => s.posts[1].id = "", "posts[1].id");
            Reject(s => s.posts[1].id = s.posts[0].id, "posts[1].id");
            Reject(s => s.posts[2].time = "25:07", "posts[2].time");
            Reject(s => s.posts[0].words = s.posts[1].words, "posts[0].words");
            Reject(s => s.letters[1].link = "missing", "letters[1].link");
            Reject(s => s.trend.wrongPost = s.trend.attachedPost, "trend.wrongPost");
            Reject(s => s.trend.attachedPost = s.trend.basePost, "trend.basePost");
            Reject(s => s.letters[0].good = s.letters[0].best, "letters[0].good");
            Reject(s => s.letters[1].best[0] = "PUDDING", "letters[1].best");
            Reject(s => s.letters[2].superReaction.media = "missing", "letters[2].superReaction.media");
            Reject(s => s.letters = s.letters.Take(4).ToArray(), "letters");
        }
    }
}
