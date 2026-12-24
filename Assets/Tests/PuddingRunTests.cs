using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class PuddingRunTests
    {
        private PuddingRun run;

        [SetUp]
        public void SetUp() => run = new PuddingRun(PuddingStage.Load());

        [Test]
        public void ConnectionUsesTheOriginalPostOrderAndKeepsTheDraftLockedOnMisses()
        {
            Assert.That(run.Connect("T106", "T106"), Is.EqualTo(Connection.Invalid));
            Assert.That(run.Connect("T104", "T106"), Is.EqualTo(Connection.Miss));
            Assert.That(run.Connect("T106", "T105"), Is.EqualTo(Connection.Near));
            Assert.That(run.Publish("SMILE"), Is.EqualTo(Judgment.None));
            Assert.That((run.Followers, run.Suspicion), Is.EqualTo((0, 0)));
            Assert.That(run.Connect("T106", "T104"), Is.EqualTo(Connection.Found));
            Assert.That(run.Publish("SMILE"), Is.EqualTo(Judgment.Good));
            Assert.That(run.Publish("COLD"), Is.EqualTo(Judgment.None));
        }

        [TestCase("SMILE", "COMFORT", Judgment.Super, 720, 0)]
        [TestCase("CHEER", "SAD", Judgment.Good, 685, 0)]
        [TestCase("JOIN", "COLD", Judgment.Wrong, 620, 8)]
        [TestCase("LOVE", "SMILE", Judgment.Wrong, 620, 8)]
        [TestCase("COLD", "COLD", Judgment.Wrong, 0, 20)]
        [TestCase(null, "COMFORT", Judgment.Super, 70, 0)]
        [TestCase(null, "COLD", Judgment.Wrong, 0, 8)]
        public void ReplyAndCountersMatchTheHtml(string upload, string reply, Judgment expected, int followers, int suspicion)
        {
            if (upload != null)
            {
                run.Connect("T106", "T104");
                Assert.That(run.Publish(upload), Is.EqualTo(upload == "COLD" ? Judgment.Wrong : Judgment.Good));
            }

            Assert.That(run.Reply(reply), Is.EqualTo(Judgment.None));
            Assert.That(run.OpenEvening(false), Is.EqualTo(upload != null));
            if (upload == null)
                Assert.That(run.OpenEvening(true), Is.True);

            Assert.That(run.Reply(reply), Is.EqualTo(expected));
            Assert.That((run.Followers, run.Suspicion), Is.EqualTo((followers, suspicion)));
            Assert.That(run.Reply("COMFORT"), Is.EqualTo(Judgment.None));
            Assert.That(run.SkipLetter(), Is.False);
        }

        [Test]
        public void SkippedLetterIsFinalAndDoesNotChangeCounters()
        {
            Assert.That(run.SkipLetter(), Is.False);
            Assert.That(run.OpenEvening(true), Is.True);
            Assert.That(run.SkipLetter(), Is.True);
            Assert.That(run.ReplyJudgment, Is.EqualTo(Judgment.Skipped));
            Assert.That(run.Reply("COMFORT"), Is.EqualTo(Judgment.None));
            Assert.That((run.Followers, run.Suspicion), Is.EqualTo((0, 0)));
        }
    }
}
