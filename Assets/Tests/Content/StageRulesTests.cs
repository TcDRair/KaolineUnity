using System;
using System.Linq;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageRulesTests
    {
        private StageDefinition pilot;

        [SetUp]
        public void LoadStage() => pilot = StageCatalog.Load().Find("pudding-pilot");

        [Test]
        public void PilotKeepsItsFiveCommentRules()
        {
            var catalog = StageCatalog.Load();
            Assert.That(catalog.Find("pudding-pilot"), Is.Not.Null);
            Assert.That(pilot.rules, Is.EqualTo("pilot-v1"));
            Assert.That(pilot.letters.Length, Is.EqualTo(5));
        }

        [Test]
        public void ExactlyOneOf45PairsWorksInBothOrders()
        {
            int checkedPairs = 0, found = 0;
            foreach (var a in pilot.posts)
            foreach (var b in pilot.posts)
            {
                var run = new StageRun(pilot);
                bool hit = (a.id == "PT101" && b.id == "PT104") || (a.id == "PT104" && b.id == "PT101");
                var expected = a == b ? Connection.Invalid : hit ? Connection.Found : Connection.Miss;
                Assert.That(run.Connect(a.id, b.id), Is.EqualTo(expected), $"{a.id} {b.id}");
                Assert.That(run.HasDraft, Is.EqualTo(hit));
                Assert.That((run.Followers, run.Suspicion), Is.EqualTo((0, 0)));
                if (a != b) checkedPairs++;
                if (run.HasDraft) found++;
            }
            Assert.That(checkedPairs, Is.EqualTo(90));
            Assert.That(found, Is.EqualTo(2));
            Assert.That(new StageRun(pilot).Connect("PT101", "missing"), Is.EqualTo(Connection.Invalid));
        }

        [TestCase(0, "SMILE", 40)]
        [TestCase(1, "SMILE", 40)]
        [TestCase(1, "LOVE", 60)]
        [TestCase(30, "PUDDING", 60)]
        public void PilotRequiresOneUploadAndPaysAtMostOneBonus(int count, string symbol, int expected)
        {
            var run = new StageRun(pilot);
            Assert.That(run.OpenEvening(), Is.False);
            run.Connect("PT101", "PT105");
            Assert.That(run.PublishSymbols(new[] { "LOVE" }), Is.False);
            run.Connect("PT104", "PT101");
            Assert.That(run.PublishSymbols(Enumerable.Repeat("LOVE", 31).ToArray()), Is.False);
            Assert.That(run.PublishSymbols(new[] { "missing" }), Is.False);
            Assert.That(run.PublishSymbols(Enumerable.Repeat(symbol, count).ToArray()), Is.True);
            Assert.That(run.Upload.Symbols.Count, Is.EqualTo(count));
            Assert.That(run.PublishSymbols(new[] { "LOVE" }), Is.False);
            Assert.That(run.Followers, Is.EqualTo(expected));
            Assert.That(run.OpenEvening(), Is.True);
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
            void Reject(Action<StageDefinition> mutate, string field)
            {
                var copy = StageCatalog.Read<StageDefinition>("PuddingPilot");
                mutate(copy);
                var error = Assert.Throws<FormatException>(() => StageValidator.Check(copy, index, path => path != "Media/missing"));
                Assert.That(error.Message, Does.Contain("pudding-pilot").And.Contain(field));
            }

            Reject(s => s.posts[1].id = "", "posts[1].id");
            Reject(s => s.posts[1].id = s.posts[0].id, "posts[1].id");
            Reject(s => s.posts[2].time = "25:07", "posts[2].time");
            Reject(s => s.posts[0].words = s.posts[1].words, "posts[0].words");
            Reject(s => s.letters[1].link = "missing", "letters[1].link");
            Reject(s => s.letters[0].avatar = "missing", "letters[0].avatar");
            Reject(s => s.rules = "unsupported", "rules");
            Reject(s => s.trend.clueIds = null, "trend.clueIds");
            Reject(s => s.trend.clueIds = Array.Empty<string>(), "trend.clueIds");
            Reject(s => s.trend.clueIds[1] = s.trend.clueIds[0], "trend.clueIds[1]");
            Reject(s => s.trend.clueIds[0] = "missing", "trend.clueIds[0]");
            Reject(s => s.letters[0].good = s.letters[0].best, "letters[0].good");
            Reject(s => s.letters[1].best[0] = "PUDDING", "letters[1].best");
            Reject(s => s.letters[2].superReaction.desktopText = " ", "letters[2].superReaction.desktopText");
            Reject(s => s.letters[2].superReaction.media = "missing", "letters[2].superReaction.media");
            Reject(s => s.letters = s.letters.Take(4).ToArray(), "letters");
        }
    }
}
