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
            TextTokenScanner.Key(value ?? "").Replace(" ", "").Replace("　", "").Replace("`", "'");

        internal static VisualElement Source(VisualElement row, Post post, Face face)
        {
            if (row == null || post == null || face == null) return null;
            string key = LocationKey(face.body);
            var clue = post.clues?.FirstOrDefault(c => c.anchor is ClueAnchor.Body or ClueAnchor.Comment &&
                LocationKey(c.tokenText) == key);
            if (clue != null && row.Q("piece-" + clue.id) is VisualElement token) return token;
            if (row.Q("reveal-" + face.id) is VisualElement reveal) return reveal;
            var body = row.Q("body-" + post.id);
            if (LocationKey(post.body).Contains(key)) return body;
            for (int i = 0; i < (post.comments?.Length ?? 0); i++)
                if (LocationKey(post.comments[i].body).Contains(key))
                    return row.Q("feed-comment-" + i) ?? body;
            return body;
        }

        internal static VisualElement TargetElement(VisualElement frame, Message message, Face face)
        {
            if (frame == null || message == null || face == null) return null;
            if (message is Post post) return Source(frame.Q("post-" + post.id), post, face);
            var card = frame.Q("comment-" + message.id);
            return card?.Q("reveal-" + face.id) ?? card?.Q(className: "thread-words");
        }

        internal static void ClearOutlines(VisualElement root)
        {
            if (root == null) return;
            foreach (var old in root.Query(className: "discover-outline").ToList())
                old.RemoveFromHierarchy();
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

        internal static void ShowNext(VisualElement layer, StageRun run, StageArt art)
        {
            var queue = run.DiscoveryNotices;
            if (queue.Count == 0 || layer.Q("discovery-notice") != null) return;
            var (face, tutorial) = queue.Peek();
            var card = Box("discovery-notice");
            card.name = "discovery-notice";
            // Keep the scissors tutorial and campaign lessons unobstructed.
            if (layer.parent?.Q("tutorial-layer") != null ||
                layer.parent?.parent?.Q(className: "tutorial-layer") != null)
            {
                card.style.top = StyleKeyword.Auto;
                card.style.bottom = 96;
            }
            card.pickingMode = PickingMode.Ignore;
            card.userData = face.id;
            card.Add(art.Picture("Words/" + face.words, "notice-face"));
            var copy = Box("discovery-copy");
            copy.pickingMode = PickingMode.Ignore;
            copy.Add(Text("새 카오모지를 발견했어요!", "notice-title"));
            if (tutorial)
            {
                var help = Text("피드와 댓글을 천천히 살펴보세요.\n발견한 카오모지는 글과 답장에 쓸 수 있어요.", "notice-help", "discovery-guide");
                BindWordWrap(help, help.text);
                copy.Add(help);
            }
            card.Add(copy);
            void Advance()
            {
                if (card.parent != layer) return;
                card.RemoveFromHierarchy();
                queue.Dequeue();
                ShowNext(layer, run, art);
            }
            if (tutorial) card.Add(Control("", Advance, "art-TutorialNext", "discovery-next"));
            layer.Add(card);
            layer.BringToFront();
            card.schedule.Execute(Advance).StartingIn(tutorial ? 7000 : 2400);
        }

        internal static void Bind(VisualElement frame, StageRun run, StageArt art)
        {
            frame.Q("discovery-layer")?.RemoveFromHierarchy();
            var layer = Box("discovery-layer");
            layer.name = "discovery-layer";
            layer.pickingMode = PickingMode.Ignore;
            layer.StretchToParentSize();
            frame.Add(layer);
            ShowNext(layer, run, art);
            var task = frame.Q("keyboard-indicator");
            if (task == null) return;
            float nextFlight = 0;
            IVisualElementScheduledItem pulse = null;
            void Reset() => task.RemoveFromClassList("absorb-pulse");

            void Fly(Message message, Face face, VisualElement source)
            {
                var motion = MotionProfile.Load(StudioMotion.Discover);
                VisualElement ResolveSource()
                {
                    if (source != null && source.panel != null && source.worldBound.height > 0)
                        return source;
                    var found = TargetElement(frame, message, face);
                    if (found != null && found.panel != null && found.worldBound.height > 0)
                        source = found;
                    return source;
                }
                Vector2 CurrentCenter(Vector2 fallback)
                {
                    var current = ResolveSource();
                    if (current == null || current.panel == null || !(current.worldBound.height > 0))
                        return fallback;
                    return current.ChangeCoordinatesTo(frame, current.contentRect).center;
                }

                var start = CurrentCenter(frame.contentRect.center);
                var highlight = Box("discover-outline");
                highlight.name = "discover-outline";
                highlight.pickingMode = PickingMode.Ignore;
                highlight.StretchToParentSize();
                bool highlightAttached = false;
                var orb = Box("discover-orb");
                orb.name = "discover-" + face.id;
                orb.pickingMode = PickingMode.Ignore;
                var faceImage = art.Picture("Words/" + face.words, "discover-face");
                orb.Add(faceImage);
                var notes = new[] { 75, 85, 92, 97, 100, 110 }
                    .Select(size => (size, texture: art.Load($"Art/Final/Day1Motion/Note{size:000}"))).ToArray();
                layer.BringToFront();
                layer.Add(orb);
                float begin = Mathf.Max(Time.realtimeSinceStartup, nextFlight);
                nextFlight = begin + motion.Total;
                bool flightStarted = false;
                void Tick()
                {
                    float elapsed = Time.realtimeSinceStartup - begin;
                    if (elapsed < 0f)
                    {
                        start = CurrentCenter(start);
                        orb.style.opacity = 0;
                        return;
                    }
                    if (!highlightAttached)
                    {
                        var current = ResolveSource();
                        if (current != null && current.panel != null)
                        {
                            current.Add(highlight);
                            highlightAttached = true;
                        }
                    }
                    float t = 1.23f * Mathf.Clamp01((elapsed - motion.delay) / motion.duration);
                    if (elapsed >= motion.Total)
                    {
                        orb.RemoveFromHierarchy();
                        task.AddToClassList("absorb-pulse");
                        pulse?.Pause();
                        pulse = layer.schedule.Execute(Reset).StartingIn(130);
                        return;
                    }
                    float flight = Mathf.InverseLerp(.63f, 1.10f, t);
                    if (flight <= 0f)
                    {
                        start = CurrentCenter(start);
                    }
                    else if (!flightStarted)
                    {
                        start = CurrentCenter(start);
                        flightStarted = true;
                    }
                    var end = frame.WorldToLocal(task.worldBound.center);
                    var center = Vector2.Lerp(start, end, flight) + motion.Position(StudioMotion.Discover, flight);
                    float pop = t < .50f ? 100 + 10 * Mathf.Sin(Mathf.InverseLerp(.30f, .50f, t) * Mathf.PI) :
                        Mathf.Lerp(100, 75, flight);
                    var note = notes.OrderBy(item => Mathf.Abs(item.size - pop)).First();
                    float faceWidth = faceImage.image ? faceImage.image.width : 100;
                    float width = (faceWidth + 28) * note.size / 100f;
                    float height = note.texture ? note.texture.height : 40;
                    orb.style.backgroundImage = new StyleBackground(note.texture);
                    orb.style.width = Mathf.Round(width);
                    orb.style.height = height;
                    orb.style.left = Mathf.Round(center.x - width / 2);
                    orb.style.top = Mathf.Round(center.y - height / 2);
                    orb.style.opacity = t < .30f || t >= 1.10f ? 0 : 1;
                    if (highlight.parent != null)
                    {
                        float fill = t < .30f ? Mathf.InverseLerp(0, .30f, t) : t < .73f ? 1 : 0;
                        highlight.style.backgroundColor = new Color(.55f, .85f, .98f, .45f * fill);
                        highlight.style.borderBottomWidth = highlight.style.borderTopWidth =
                            highlight.style.borderLeftWidth = highlight.style.borderRightWidth = t >= .30f ? 1 : 0;
                    }
                }
                Tick();
                orb.schedule.Execute(Tick).Every(16);
            }
            void Discovered(Message message, IReadOnlyList<Face> faces)
            {
                ShowNext(layer, run, art);
                ClearOutlines(frame);
                foreach (var face in faces)
                {
                    if (message is Post post)
                    {
                        var row = frame.Q("post-" + post.id);
                        if (row != null) Fly(message, face, Source(row, post, face));
                    }
                    else
                    {
                        // The first letter is selected while ReplyView is still being built.
                        var currentFace = face;
                        layer.schedule.Execute(() =>
                        {
                            var words = TargetElement(frame, message, currentFace);
                            if (words == null) return;
                            void Launch()
                            {
                                if (words.panel != null && words.worldBound.height > 0)
                                    Fly(message, currentFace, words);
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
