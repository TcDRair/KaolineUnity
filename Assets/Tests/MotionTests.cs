using NUnit.Framework;
using UnityEngine;

namespace Kaoline.Tests
{
    public class MotionTests
    {
        [TestCase(StudioMotion.Cut)]
        [TestCase(StudioMotion.Attach)]
        [TestCase(StudioMotion.Drop)]
        [TestCase(StudioMotion.Tear)]
        public void DelayedMotionCanSeekAndFinishWithoutChangingTheSource(StudioMotion id)
        {
            var source = MotionProfile.Load(id);
            Assert.That(source, Is.Not.Null);
            var delay = source.delay;
            var copy = Object.Instantiate(source);
            try
            {
                copy.delay = .4f;
                copy.duration = 1;
                copy.curve = AnimationCurve.Linear(0, 0, 1, 1);
                Assert.That(copy.Sample(.3f), Is.Zero);
                Assert.That(copy.Sample(copy.Total), Is.EqualTo(1));
                Assert.That(copy.Sample(.9f), Is.EqualTo(.5f).Within(.001f));
                Assert.That(copy.Sample(0), Is.Zero);
                var end = id == StudioMotion.Attach ? Vector2.zero : copy.offset;
                Assert.That(Vector2.Distance(copy.Position(id, 1), end), Is.LessThan(.001f));
                Assert.That(source.delay, Is.EqualTo(delay));
            }
            finally { Object.DestroyImmediate(copy); }
        }
    }
}
