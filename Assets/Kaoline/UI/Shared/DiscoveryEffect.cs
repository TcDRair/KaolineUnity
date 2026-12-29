using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class DiscoveryEffect
    {
        private const float Dwell = .25f;

        // Some legacy comment images use different spacing or a backtick in the same face.
        private static string LocationKey(string value) =>
            TextTokenScanner.Key(value ?? "").Replace(" ", "").Replace("`", "'");

        private static VisualElement Source(VisualElement row, Post post, Face face)
        {
            string key = LocationKey(face.body);
            var clue = post.clues?.FirstOrDefault(c => c.anchor is ClueAnchor.Body or ClueAnchor.Comment &&
                LocationKey(c.tokenText) == key);
            if (clue != null && row.Q("piece-" + clue.id) is VisualElement token) return token;
            var body = row.Q("body-" + post.id);
            if (LocationKey(post.body).Contains(key)) return body;
            for (int i = 0; i < (post.comments?.Length ?? 0); i++)
                if (LocationKey(post.comments[i].body).Contains(key))
                    return row.Q("feed-comment-" + i) ?? body;
            return body;
        }

        internal static void Observe(StageRun run, Post post, VisualElement row, ScrollView scroll)
        {
            VisualElement app = null;
            var groups = post.reveals.Select(run.Stage.FindFace)
                .Where(f => f != null && !f.emoji && !run.Available(f))
                .GroupBy(f => Source(row, post, f));
            foreach (var group in groups)
            {
                var source = group.Key;
                var faces = group.ToArray();
                float since = -1;
                IVisualElementScheduledItem timer = null;
                void Check()
                {
                    if (run.IsEvening || run.Upload != null || faces.All(run.Available))
                    {
                        timer.Pause();
                        return;
                    }
                    if (app == null)
                    {
                        app = scroll.parent;
                        while (app != null && app.name != "app") app = app.parent;
                    }
                    var viewport = scroll.contentViewport;
                    // Inline tokens live under disabled cut buttons until scissors are toggled.
                    if (!row.enabledInHierarchy || app?.resolvedStyle.display == DisplayStyle.None ||
                        !(source.worldBound.height > 0) ||
                        !viewport.worldBound.Contains(source.worldBound.center) ||
                        source.resolvedStyle.visibility != Visibility.Visible)
                    {
                        since = -1;
                        return;
                    }
                    float now = Time.realtimeSinceStartup;
                    if (since < 0) since = now;
                    if (now - since < Dwell) return;
                    timer.Pause();
                    run.Witness(post, face => faces.Contains(face));
                }
                timer = source.schedule.Execute(Check).Every(32);
            }
        }

        internal static void Bind(VisualElement frame, StageRun run, StageArt art)
        {
            frame.Q("discovery-layer")?.RemoveFromHierarchy();
            var layer = Box("discovery-layer");
            layer.name = "discovery-layer";
            layer.pickingMode = PickingMode.Ignore;
            layer.StretchToParentSize();
            frame.Add(layer);
            var profile = frame.Q("profile");
            var anchor = profile.Q(className: "character-absorb-anchor") ?? profile;
            var task = frame.Q("show-profile");
            float nextFlight = 0;
            IVisualElementScheduledItem pulse = null;
            void Reset()
            {
                profile.RemoveFromClassList("absorbing");
                task.RemoveFromClassList("absorb-pulse");
            }
            void Arrive(bool minimized)
            {
                Reset();
                if (minimized) task.AddToClassList("absorb-pulse");
                else profile.AddToClassList("absorbing");
                pulse?.Pause();
                pulse = layer.schedule.Execute(Reset).StartingIn(450);
            }
            void Fly(Face face, Vector2 start)
            {
                var motion = MotionProfile.Load(StudioMotion.Discover);
                var orb = Box("discover-orb");
                orb.name = "discover-" + face.id;
                orb.pickingMode = PickingMode.Ignore;
                orb.Add(art.Picture("Words/" + face.words, "discover-face"));
                var spark = Box("art-Emoji05_Star discover-spark");
                spark.pickingMode = PickingMode.Ignore;
                orb.Add(spark);
                layer.BringToFront();
                layer.Add(orb);
                float begin = Mathf.Max(Time.realtimeSinceStartup, nextFlight);
                nextFlight = begin + .18f;
                void Tick()
                {
                    float elapsed = Time.realtimeSinceStartup - begin;
                    bool minimized = profile.resolvedStyle.display == DisplayStyle.None;
                    if (elapsed >= motion.Total)
                    {
                        orb.RemoveFromHierarchy();
                        Arrive(minimized);
                        return;
                    }
                    float t = motion.Sample(elapsed);
                    var end = frame.WorldToLocal((minimized ? task : anchor).worldBound.center);
                    var center = Vector2.Lerp(start, end, t) + motion.Position(StudioMotion.Discover, t);
                    center.y = Mathf.Max(32, center.y);
                    orb.style.left = center.x - 68;
                    orb.style.top = center.y - 32;
                    orb.style.opacity = elapsed < motion.delay ? 0 : 1;
                    orb.style.scale = new Scale(Vector3.one * Mathf.Lerp(1, .15f, Mathf.SmoothStep(0, 1, (t - .72f) / .28f)));
                    orb.style.rotate = new Rotate(Angle.Degrees(motion.Rotation(StudioMotion.Discover, t)));
                }
                Tick();
                orb.schedule.Execute(Tick).Every(16);
            }
            void Discovered(Message message, IReadOnlyList<Face> faces)
            {
                foreach (var face in faces)
                {
                    if (message is Post post)
                    {
                        var row = frame.Q("post-" + post.id);
                        if (row != null) Fly(face, frame.WorldToLocal(Source(row, post, face).worldBound.center));
                    }
                    else
                    {
                        // The first letter is selected while ReplyView is still being built.
                        layer.schedule.Execute(() =>
                        {
                            var words = frame.Q("comment-" + message.id)?.Q(className: "thread-words");
                            if (words == null) return;
                            void Launch()
                            {
                                if (words.panel != null && words.worldBound.height > 0)
                                    Fly(face, frame.WorldToLocal(words.worldBound.center));
                            }
                            // Wait for the thread's initial layout and ScrollTo before reading its position.
                            words.schedule.Execute(Launch);
                        });
                    }
                }
            }
            void Unbind(DetachFromPanelEvent evt)
            {
                run.Discovered -= Discovered;
                frame.UnregisterCallback<DetachFromPanelEvent>(Unbind);
                Reset();
            }
            run.Discovered += Discovered;
            frame.RegisterCallback<DetachFromPanelEvent>(Unbind);
        }
    }
}
