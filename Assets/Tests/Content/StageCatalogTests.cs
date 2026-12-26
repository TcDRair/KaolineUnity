using System;
using System.Linq;
using NUnit.Framework;

namespace Kaoline.Tests
{
    public sealed class StageCatalogTests
    {
        private StageDefinition first, second;
        private StageCatalog catalog;

        [SetUp]
        public void Prepare()
        {
            first = StageCatalog.Read<StageDefinition>("PuddingPilot");
            second = StageCatalog.Read<StageDefinition>("PuddingPilot");
            second.id = "test-day-two";
            second.order = first.order + 1;
            second.day = 2;
            second.commentCount = 3;
            second.letters = second.letters.Take(second.commentCount).ToArray();
            foreach (var letter in second.letters) letter.cropLeft = 0;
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
            foreach (var letter in second.letters) run.Reply(letter.id, letter.best[0]);
            Assert.That(run.Complete, Is.True);
            var saved = SaveService.Encode(session);
            Assert.That(SaveService.TryDecode(saved, first, out _), Is.False);
            Assert.That(SaveService.TryDecode(saved, second, out var resumed), Is.True);
            Assert.That(resumed.Run.Answered, Is.EqualTo(3));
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
