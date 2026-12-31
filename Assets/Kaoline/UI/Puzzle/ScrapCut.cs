using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class ScrapCut
    {
        internal sealed class PhotoButton : Button
        {
            internal Func<Vector2, bool> Hit;
            public override bool ContainsPoint(Vector2 localPoint) =>
                base.ContainsPoint(localPoint) && (Hit == null || Hit(this.LocalToWorld(localPoint)));
        }

        internal static Image Source(VisualElement row, ScrapPiece post) =>
            (post.clue != null ? row.Q<Image>("piece-" + post.id) : post.Kind == ScrapKind.Image ? row.Q<Image>(className: "photo-image") : null)
            ?? row.Q<Image>(className: "words");

        private static Rect Fitted(Image source)
        {
            var rect = source.contentRect;
            if (!source.image || source.scaleMode != ScaleMode.ScaleToFit) return rect;
            var size = new Vector2(source.image.width, source.image.height);
            size *= Mathf.Min(rect.width / size.x, rect.height / size.y);
            return new Rect(rect.center - size / 2, size);
        }

        internal static Rect CutBounds(Image source, CuttableScrap cut, VisualElement host)
        {
            var rect = Fitted(source);
            var min = rect.size;
            var max = Vector2.zero;
            foreach (var p in CuttableScrap.Outline(cut, rect.size))
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return source.ChangeCoordinatesTo(host, new Rect(rect.position + min, max - min));
        }

        internal static bool InView(ScrollView scroll, Image source)
        {
            var viewport = scroll.contentViewport;
            var bounds = source.ChangeCoordinatesTo(viewport, Fitted(source));
            return bounds.width > 0 && bounds.height > 0 && viewport.contentRect.Contains(bounds.center);
        }

        private static Vector2[] Path(CuttableScrap cut, Vector2 size, bool text)
        {
            if (!text || size.x >= 120 && size.y >= 60) return CuttableScrap.Outline(cut, size);
            return new[] { new Vector2(-4, -4), new Vector2(size.x + 4, -4),
                size + new Vector2(4, 4), new Vector2(-4, size.y + 4) };
        }

        internal static void Bind(VisualElement row, Button button, ScrapPiece post, StageArt art)
        {
            var source = Source(row, post);
            var original = source.image;
            var cut = art.Cut(post);
            var outline = new VisualElement { name = "cut-preview", pickingMode = PickingMode.Ignore };
            outline.StretchToParentSize();
            outline.style.display = DisplayStyle.None;
            source.Add(outline);
            if (post.Kind == ScrapKind.Image)
            {
                button.style.backgroundColor = Color.clear;
                var polygon = CuttableScrap.Outline(cut, Vector2.one);
                if (button is PhotoButton photo) photo.Hit = Inside;
                button.RegisterCallback<PointerEnterEvent>(evt => Hover(evt.position));
                button.RegisterCallback<PointerMoveEvent>(evt => Hover(evt.position));
                button.RegisterCallback<PointerLeaveEvent>(_ => SetHover(false));

                void Hover(Vector2 position) => SetHover(button.ClassListContains("cut-highlight") && Inside(position));

                bool Inside(Vector2 position)
                {
                    var rect = Fitted(source);
                    var local = source.WorldToLocal(position);
                    var point = Rect.PointToNormalized(rect, local);
                    return rect.Contains(local) && PolygonScrapMasker.Inside(polygon, point.x, point.y);
                }

                void SetHover(bool hovered)
                {
                    if (hovered == button.ClassListContains("cut-hover")) return;
                    button.EnableInClassList("cut-hover", hovered);
                    outline.MarkDirtyRepaint();
                }
            }
            else
            {
                button.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    button.EnableInClassList("cut-hover", button.ClassListContains("cut-highlight"));
                    outline.MarkDirtyRepaint();
                });
                button.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    button.RemoveFromClassList("cut-hover");
                    outline.MarkDirtyRepaint();
                });
            }
            if (cut?.preview && post.Kind != ScrapKind.Text) outline.style.backgroundImage = cut.preview;
            else outline.generateVisualContent += Draw;
            if (post.Kind == ScrapKind.Text)
                source.generateVisualContent += context =>
                {
                    if (source.ClassListContains("scrap-hole")) Draw(context);
                };
            void Draw(MeshGenerationContext context)
            {
                var rect = Fitted(source);
                var points = Path(cut, rect.size, post.Kind == ScrapKind.Text);
                for (int i = 0; i < points.Length; i++) points[i] += rect.position;
                var pen = context.painter2D;
                pen.lineWidth = 2;
                pen.strokeColor = new Color32(196, 46, 124, 255);
                pen.BeginPath();
                for (int i = 0; i < points.Length; i++)
                {
                    var a = points[i];
                    var b = points[(i + 1) % points.Length];
                    bool solid = button.ClassListContains("cut-hover");
                    int count = solid ? 1 : Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / 16));
                    for (int j = 0; j < count; j++)
                    {
                        pen.MoveTo(Vector2.Lerp(a, b, (float)j / count));
                        pen.LineTo(Vector2.Lerp(a, b, (j + (solid ? 1 : .625f)) / count));
                    }
                }
                pen.Stroke();
            }
            source.userData = (original, cut);
        }

        internal static void ShowHole(VisualElement row, ScrapPiece post, bool selected)
        {
            var source = Source(row, post);
            var (original, cut) = ((Texture, CuttableScrap))source.userData;
            source.EnableInClassList("scrap-hole", selected && (post.Kind == ScrapKind.Text || cut == null || !cut.hole));
            source.image = selected ? (post.Kind == ScrapKind.Text ? null : cut?.hole) : original;
            source.EnableInClassList("cutout-back", selected && post.cut?.hole);
            source.Q("cut-preview").style.display = DisplayStyle.None;
        }

        private static void Reject(VisualElement root, Image source, VisualElement target, ScrapPiece post, Action finish)
        {
            var (_, cut) = ((Texture, CuttableScrap))source.userData;
            var ghost = new Image
            {
                name = "rejected-piece", image = cut?.piece ? cut.piece : source.image,
                pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit
            };
            var size = ghost.image ? new Vector2(ghost.image.width, ghost.image.height) : new Vector2(124, 42);
            bool text = post.Kind == ScrapKind.Text;
            var impact = Resources.Load<Texture2D>("Kaoline/Art/Final/Day1Motion/RejectImpact");
            var droop = Resources.Load<Texture2D>("Kaoline/Art/Final/Day1Motion/RejectDroop");
            var land = Resources.Load<Texture2D>("Kaoline/Art/Final/Day1Motion/RejectLand");
            var original = ghost.image;
            ghost.style.position = Position.Absolute;
            ghost.style.width = size.x;
            ghost.style.height = size.y;
            ghost.style.visibility = Visibility.Hidden;
            root.Q("cut-animation").Add(ghost);
            ShowHole(root.Q("post-" + post.post.id), post, true);
            var start = root.WorldToLocal(source.worldBound.center);
            float begin = Time.realtimeSinceStartup;
            ghost.schedule.Execute(() =>
            {
                float elapsed = Time.realtimeSinceStartup - begin;
                if (elapsed >= 1.23f || source.panel == null || target.panel == null)
                {
                    finish();
                    return;
                }
                float phase = elapsed - .50f;
                float trip = phase < 0 ? elapsed / .50f : 1 - Mathf.InverseLerp(.17f, .63f, phase);
                var end = root.WorldToLocal(target.worldBound.center);
                var center = Vector2.Lerp(start, end, trip) - size / 2;
                ghost.style.visibility = Visibility.Visible;
                ghost.style.left = Mathf.Round(center.x);
                ghost.style.top = Mathf.Round(center.y + (phase < 0 ? -48 : 74) * Mathf.Sin(Mathf.PI * trip));
                target.style.translate = new Translate(0, phase >= 0 && phase < .10f ? 8 : 0);
                if (text)
                    ghost.image = phase < 0 ? original : phase < .10f ? impact : phase < .63f ? droop : land;
            }).Every(16);
        }

        internal static void Play(VisualElement root, Image source, VisualElement target, ScrapPiece post, Action done, bool reject = false)
        {
            var (_, cut) = ((Texture, CuttableScrap))source.userData;
            var frame = root.Q("desktop-frame");
            var rect = Fitted(source);
            var start = source.ChangeCoordinatesTo(root, rect.position);
            var size = source.ChangeCoordinatesTo(root, rect.max) - start;
            var points = Path(cut, size, post.Kind == ScrapKind.Text);
            float length = 0;
            var min = points[0];
            var max = points[0];
            for (int i = 0; i < points.Length; i++)
            {
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
                length += Vector2.Distance(points[i], points[(i + 1) % points.Length]);
            }
            var origin = start + (min + max) / 2;
            var destination = target.Q(className: "paper-slot") ?? target;

            var curtain = Box("cut-curtain");
            curtain.name = "cut-animation";
            curtain.StretchToParentSize();
            var scissors = new Image { scaleMode = ScaleMode.ScaleToFit };
            var open = Resources.Load<Texture2D>("Kaoline/Art/Final/Day1Motion/ScissorsOpen");
            var closed = Resources.Load<Texture2D>("Kaoline/Art/Final/Day1Motion/ScissorsClosed");
            var trace = Box("cut-trace");
            trace.StretchToParentSize();
            float traced = 0;
            trace.generateVisualContent += context =>
            {
                if (traced <= 0) return;
                var pen = context.painter2D;
                pen.strokeColor = new Color32(57, 41, 82, 255);
                pen.lineWidth = 2;
                pen.BeginPath();
                pen.MoveTo(start + points[0]);
                float remaining = traced;
                for (int i = 0; i < points.Length && remaining > 0; i++)
                {
                    var a = points[i];
                    var b = points[(i + 1) % points.Length];
                    float segment = Vector2.Distance(a, b);
                    if (segment <= 0) continue;
                    pen.LineTo(start + Vector2.Lerp(a, b, Mathf.Min(1, remaining / segment)));
                    remaining -= segment;
                }
                pen.Stroke();
            };
            var pixels = cut?.piece ? cut.piece : source.image;
            var piece = new PaperBands(new[] { pixels }) { name = "flying-piece" };
            var crumbs = new Image
            {
                image = Resources.Load<Texture2D>("Kaoline/Art/Final/Day1Motion/Crumbs"),
                scaleMode = ScaleMode.ScaleToFit
            };
            crumbs.style.display = DisplayStyle.None;
            var icon = frame.Q("post-" + post.post.id)?.Q(className: "scissors");
            var skip = Control("", Finish, "cut-skip", "skip-cut");
            skip.StretchToParentSize();
            curtain.Add(trace);
            curtain.Add(crumbs);
            curtain.Add(scissors);
            curtain.Add(piece);
            curtain.Add(skip);
            frame.AddToClassList("cut-blocked");
            frame.SetEnabled(false);
            root.Add(curtain);
            skip.Focus();
            var preview = source.Q("cut-preview");
            if (icon != null) icon.style.visibility = Visibility.Hidden;
            if (preview != null) preview.style.display = DisplayStyle.Flex;
            var cutting = MotionProfile.Load(StudioMotion.Cut);
            var attaching = MotionProfile.Load(StudioMotion.Attach);
            float cutTime = cutting.Total * (post.Kind == ScrapKind.Text ? .5f : 1);
            var pieceSize = new Vector2(pixels.width, pixels.height);
            float begin = Time.realtimeSinceStartup;
            IVisualElementScheduledItem timer = null;
            timer = curtain.schedule.Execute(Tick).Every(16);
            if (size.x > 0 && size.y > 0) Tick();

            void Finish()
            {
                if (curtain.parent == null) return;
                if (reject)
                {
                    target.style.translate = StyleKeyword.Null;
                    ShowHole(frame.Q("post-" + post.post.id), post, false);
                }
                curtain.RemoveFromHierarchy();
                if (icon != null) icon.style.visibility = Visibility.Visible;
                frame.SetEnabled(true);
                frame.RemoveFromClassList("cut-blocked");
                done?.Invoke();
            }

            void Tick()
            {
                float time = Time.realtimeSinceStartup - begin;
                if (reject && time >= cutTime)
                {
                    timer.Pause();
                    scissors.style.display = trace.style.display = DisplayStyle.None;
                    Reject(root, source, target, post, Finish);
                    return;
                }
                if (time >= cutTime + attaching.Total) { Finish(); return; }
                bool flying = time >= cutTime;
                scissors.style.display = flying ? DisplayStyle.None : DisplayStyle.Flex;
                piece.style.display = flying ? DisplayStyle.Flex : DisplayStyle.None;
                if (!flying)
                {
                    float left = length * cutting.Sample(time * cutting.Total / cutTime);
                    traced = left;
                    trace.MarkDirtyRepaint();
                    scissors.image = Mathf.FloorToInt(time * 10) % 2 == 0 ? open : closed;
                    for (int i = 0; i < points.Length; i++)
                    {
                        Vector2 a = points[i], b = points[(i + 1) % points.Length];
                        float distance = Vector2.Distance(a, b);
                        if (distance > 0 && left <= distance)
                        {
                            float angle = 90 * Mathf.Round(Vector2.SignedAngle(Vector2.down, b - a) / 90);
                            var blade = start + Vector2.Lerp(a, b, left / distance);
                            var scissorSize = new Vector2(scissors.image.width, scissors.image.height);
                            var handle = (Vector2)(Quaternion.Euler(0, 0, angle) * new Vector3(0, scissorSize.y / 2));
                            Place(scissors, blade + handle, scissorSize);
                            scissors.style.rotate = new Rotate(Angle.Degrees(angle));
                            break;
                        }
                        left -= distance;
                    }
                    return;
                }
                if (preview != null) preview.style.display = DisplayStyle.None;
                trace.style.display = DisplayStyle.None;
                source.image = post.Kind == ScrapKind.Text ? null : cut?.hole;
                source.EnableInClassList("cutout-back", post.cut?.hole);
                source.EnableInClassList("scrap-hole", post.Kind == ScrapKind.Text || cut == null || !cut.hole);
                var bounds = destination.ChangeCoordinatesTo(root, destination.contentRect);
                float phase = .80f * Mathf.Clamp01((time - cutTime - attaching.delay) / attaching.duration);
                var raised = origin - new Vector2(0, 16);
                if (post.Kind == ScrapKind.Image && crumbs.image)
                {
                    crumbs.style.display = DisplayStyle.Flex;
                    Place(crumbs, new Vector2(origin.x, start.y + max.y), new Vector2(crumbs.image.width, crumbs.image.height));
                }
                float flight = Mathf.InverseLerp(.17f, .50f, phase);
                var center = phase < .17f
                    ? Vector2.Lerp(origin, raised, phase / .17f)
                    : Vector2.Lerp(raised, bounds.center, flight) + attaching.Position(StudioMotion.Attach, flight);
                piece.Bend(phase);
                Place(piece, center, pieceSize);
            }

            void Place(VisualElement image, Vector2 center, Vector2 bounds)
            {
                image.style.position = Position.Absolute;
                image.style.width = bounds.x;
                image.style.height = bounds.y;
                image.style.left = Mathf.Round(center.x - bounds.x / 2);
                image.style.top = Mathf.Round(center.y - bounds.y / 2);
            }
        }
    }
}
