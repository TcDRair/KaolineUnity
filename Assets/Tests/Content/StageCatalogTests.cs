using System;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageCatalogTests
    {
        private StageDefinition first, second;
        private StageCatalog catalog;

        [Test]
        public void NeonQuoteMustReferToAnExistingCommentOrThePost()
        {
            var day = StageCatalog.Load().OnDay(7);
            var quote = day.FindPost("S7P3");
            var source = day.FindPost(quote.link);
            Assert.That(source.id, Is.EqualTo("S7P1"));
            Assert.That(quote.quoteCommentIndex, Is.Zero);
            Assert.That(source.comments[0].body, Does.Contain("👵"));
            Assert.That(source.comments[1].sameAsAuthor, Is.True);
            var words = StageCatalog.Read<WordIndex>("WordIndex");
            quote.quoteCommentIndex = -1;
            StageCatalog.ValidateStage(day, words);
            foreach (int index in new[] { -2, source.comments.Length })
            {
                quote.quoteCommentIndex = index;
                Assert.That(Assert.Throws<FormatException>(() => StageCatalog.ValidateStage(day, words)).Message,
                    Does.Contain("quoteCommentIndex"));
            }
        }

        [SetUp]
        public void Prepare()
        {
            first = StageCatalog.Read<StageDefinition>("Demo1");
            second = StageCatalog.Read<StageDefinition>("Demo2");
            catalog = new StageCatalog { primary = second.id, calendarDays = 2 };
        }

        [Test]
        public void DifferentDaysKeepIndependentProgress()
        {
            catalog.Initialize(new[] { second, first });
            Assert.That(catalog.Default, Is.SameAs(second));
            Assert.That(catalog.Stages[0], Is.SameAs(first));
            Assert.That(catalog.OnDay(2), Is.SameAs(second));
            Assert.That(SaveService.SlotFor(first), Is.Not.EqualTo("Kaoline.P3.pudding"));
            Assert.That(SaveService.SlotFor(second), Is.Not.EqualTo(SaveService.SlotFor(first)));
            var session = new GameSession(second);
            var run = session.Run;
            foreach (var clue in second.trend.clueIds) run.AddScrap(clue);
            run.PublishSymbols(Array.Empty<string>());
            run.OpenEvening();
            foreach (var post in second.posts) run.Witness(post);
            foreach (var letter in second.letters)
            {
                run.Witness(letter);
                run.Reply(letter.id, letter.best[0]);
            }
            Assert.That(run.Complete, Is.True);
            var saved = SaveService.Encode(session);
            Assert.That(SaveService.TryDecode(saved, first, out _), Is.False);
            Assert.That(SaveService.TryDecode(saved, second, out var resumed), Is.True);
            Assert.That(resumed.Run.Answered, Is.EqualTo(second.letters.Length));
        }

        [TestCase("id")]
        [TestCase("day")]
        [TestCase("order")]
        [TestCase("day range")]
        [TestCase("commentCount")]
        [TestCase("cropLeft")]
        [TestCase("primary")]
        public void RejectsInvalidCatalog(string field)
        {
            switch (field)
            {
                case "id": second.id = first.id; break;
                case "day": second.day = first.day; break;
                case "order": second.order = first.order; break;
                case "day range": second.day = catalog.calendarDays + 1; break;
                case "commentCount": second.commentCount = 0; break;
                case "cropLeft": second.letters[0].cropLeft = int.MaxValue; break;
                case "primary": catalog.primary = "missing"; break;
            }
            var error = Assert.Throws<FormatException>(() => catalog.Initialize(new[] { first, second }));
            Assert.That(error.Message, Does.Contain(field.Split(' ')[0]));
        }
    }
}
