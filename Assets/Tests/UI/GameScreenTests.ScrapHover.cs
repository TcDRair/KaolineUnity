using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed partial class GameScreenTests
    {
        [UnityTest]
        public IEnumerator ImageHoverTracksCutPolygonWithoutShrinkingClickTarget()
        {
            Press("start-run");
            Press("play-day");
            for (int i = 0; i < 6; i++) yield return null;
            Press("toggle-cut-R1");
            yield return null;
            yield return null;

            var photo = root.Q<Button>("connect-photo0");
            var source = root.Q<Image>("piece-photo0");
            Assert.That(photo.ClassListContains("cut-highlight"), Is.True);
            Assert.That(photo.resolvedStyle.backgroundColor.a, Is.Zero);

            // photo0's cut spans x = 39–61% of the image at mid-height.
            var center = source.worldBound.center;
            var outside = Rect.NormalizedToPoint(source.worldBound, new Vector2(.25f, .5f));
            Move(center, true);
            Move(outside, false);
            Assert.That(root.panel.Pick(outside), Is.SameAs(photo));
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
