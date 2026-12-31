using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed partial class GameScreenTests
    {
        [TestCase("photo5", "2-1")]
        [TestCase("photo6", "2-2")]
        [TestCase("photo7", "2-3")]
        public void CafeCluesUseFinalArtworkAndGeneratedPaths(string id, string subject)
        {
            var day = StageCatalog.Load().OnDay(2);
            var piece = day.FindPiece(id);
            var image = day.ResolveArt("Media/" + piece.media);
            Assert.That(image.name, Is.EqualTo(subject));
            Assert.That(image.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That((image.width, image.height), Is.EqualTo((536, 300)));
            Assert.That(piece.cut.hole.name, Is.EqualTo(subject + "-back"));
            Assert.That(piece.cut.piece.name, Is.EqualTo(subject + "-piece"));
            Assert.That(piece.cut.path.Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(piece.cut.ValidPath, Is.True);
            Assert.That(CuttableScrap.Decode(piece.Polygon), Is.EqualTo(piece.cut.path));
        }

        [TestCase("photo0", "1-1-1", 250, 85)]
        [TestCase("photo1", "1-1-2", 266, 118)]
        [TestCase("photo2", "1-2-2-re", 276, 150)]
        [TestCase("photo3", "1-2-1", 260, 120)]
        public void RainCluesUseTheMatchingArtworkAndCut(string id, string subject, int x, int y)
        {
            var day = StageCatalog.Load().OnDay(1);
            var piece = day.FindPiece(id);
            var image = day.ResolveArt("Media/" + piece.media);
            Assert.That(image.name, Is.EqualTo(subject));
            Assert.That(image.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That((image.width, image.height), Is.EqualTo((536, 300)));
            Assert.That(piece.cut.hole.name, Is.EqualTo(subject + "-back"));
            Assert.That(piece.cut.piece.name, Is.EqualTo(subject + "-piece"));
            var path = CuttableScrap.Decode(piece.Polygon);
            Assert.That(PolygonScrapMasker.Inside(path, (float)x / image.width, (float)y / image.height), Is.True);
            Assert.That(PolygonScrapMasker.Inside(path, .1f, .1f), Is.False);
            Assert.That(day.ResolveArt("Media/" + day.trend.resultMedia).name, Is.EqualTo("Draft_S01_Result"));
        }

        [UnityTest]
        public IEnumerator ImageHoverAndPointerPickingTrackTheSamePolygon()
        {
            ReturningPlayer();
            Press("play-day");
            for (int i = 0; i < 6; i++) yield return null;
            Press("toggle-cut-R1");
            yield return null;
            yield return null;

            var photo = root.Q<Button>("connect-photo0");
            var source = root.Q<Image>("piece-photo0");
            Assert.That(photo.ClassListContains("cut-highlight"), Is.True);
            Assert.That(photo.resolvedStyle.backgroundColor.a, Is.Zero);

            // The large rain cloud sits above the forecast icons. Account for letterboxing.
            var bounds = source.worldBound;
            float height = Mathf.Min(bounds.height, bounds.width * source.image.height / source.image.width);
            var center = bounds.center - new Vector2(0, height * .22f);
            var outside = bounds.center + new Vector2(0, height * .19f);
            Move(center, true);
            Move(outside, false);
            Assert.That(root.panel.Pick(outside), Is.Not.SameAs(photo));
            Assert.That(root.panel.Pick(center), Is.SameAs(photo));
            Move(center, true);
            Press("toggle-cut-R1");
            Assert.That(photo.ClassListContains("cut-hover"), Is.False);

            void Move(Vector2 position, bool expected)
            {
                using var move = PointerMoveEvent.GetPooled(new Event
                    { type = EventType.MouseMove, mousePosition = position });
                move.target = photo;
                photo.SendEvent(move);
                Assert.That(photo.ClassListContains("cut-hover"), Is.EqualTo(expected));
            }
        }
    }
}
