using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class ScrapCut
    {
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
                // Keep the full button for clicks, but paint and hover only the fitted cut.
                button.style.backgroundColor = Color.clear;
                var polygon = CuttableScrap.Outline(cut, Vector2.one);
                outline.generateVisualContent += context =>
                {
                    if (!button.ClassListContains("cut-highlight")) return;
                    var rect = Fitted(source);
                    var pen = context.painter2D;
                    pen.fillColor = new Color32(255, 100, 170, button.ClassListContains("cut-hover") ? (byte)77 : (byte)23);
                    pen.BeginPath();
                    pen.MoveTo(Rect.NormalizedToPoint(rect, polygon[0]));
                    for (int i = 1; i < polygon.Length; i++)
                        pen.LineTo(Rect.NormalizedToPoint(rect, polygon[i]));
                    pen.ClosePath();
                    pen.Fill(FillRule.OddEven);
                };
                button.RegisterCallback<PointerEnterEvent>(evt => Hover(evt.position));
                button.RegisterCallback<PointerMoveEvent>(evt => Hover(evt.position));
                button.RegisterCallback<PointerLeaveEvent>(_ => SetHover(false));

                void Hover(Vector2 position)
                {
                    var rect = Fitted(source);
                    var local = source.WorldToLocal(position);
                    var point = Rect.PointToNormalized(rect, local);
                    SetHover(button.ClassListContains("cut-highlight") && rect.Contains(local) &&
                        PolygonScrapMasker.Inside(polygon, point.x, point.y));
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
                    button.EnableInClassList("cut-hover", button.ClassListContains("cut-highlight")));
                button.RegisterCallback<PointerLeaveEvent>(_ => button.RemoveFromClassList("cut-hover"));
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
                    int count = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / 10));
                    for (int j = 0; j < count; j++)
                    {
                        pen.MoveTo(Vector2.Lerp(a, b, (float)j / count));
                        pen.LineTo(Vector2.Lerp(a, b, (j + .6f) / count));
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
            source.Q("cut-preview").style.display = DisplayStyle.None;
        }

        internal static void Reject(VisualElement root, Image source, VisualElement target, ScrapPiece post)
        {
            if (root.Q("rejected-piece") != null) return;
            var (_, cut) = ((Texture, CuttableScrap))source.userData;
            var ghost = new Image
            {
                name = "rejected-piece", image = cut?.piece ? cut.piece : source.image,
                pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit
            };
            var size = post.Kind == ScrapKind.Image ? new Vector2(108, 92) : new Vector2(124, 42);
            ghost.style.position = Position.Absolute;
            ghost.style.width = size.x;
            ghost.style.height = size.y;
            ghost.style.visibility = Visibility.Hidden;
            root.Add(ghost);
            var start = root.WorldToLocal(source.worldBound.center);
            var motion = MotionProfile.Load(StudioMotion.Drop);
            float begin = Time.realtimeSinceStartup;
            ghost.schedule.Execute(() =>
            {
                float elapsed = Time.realtimeSinceStartup - begin;
                if (elapsed >= motion.Total * 2 || source.panel == null || target.panel == null)
                {
                    ghost.RemoveFromHierarchy();
                    return;
                }
                float t = motion.Sample(elapsed / 2);
                float trip = t < .45f ? t / .45f : (1 - t) / .55f;
                var end = root.WorldToLocal(target.worldBound.center);
                var center = Vector2.Lerp(start, end, trip) - size / 2;
                ghost.style.visibility = Visibility.Visible;
                ghost.style.left = center.x;
                ghost.style.top = center.y + (t < .45f ? -48 : 74) * Mathf.Sin(Mathf.PI * trip);
                float impact = Mathf.Pow(trip, 8);
                ghost.style.scale = new Scale(new Vector3(1 + .24f * impact, 1 - .26f * impact, 1));
                ghost.style.rotate = new Rotate(Angle.Degrees(motion.degrees * Mathf.Sin(2 * Mathf.PI * t)));
            }).Every(16);
        }

        internal static void Play(VisualElement root, Image source, VisualElement target, ScrapPiece post, Action done)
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
            var scissors = Box("scissors");
            var piece = new Image { image = cut?.piece ? cut.piece : source.image, scaleMode = ScaleMode.ScaleToFit };
            var skip = Control("", Finish, "cut-skip", "skip-cut");
            skip.StretchToParentSize();
            curtain.Add(scissors);
            curtain.Add(piece);
            curtain.Add(skip);
            frame.AddToClassList("cut-blocked");
            frame.SetEnabled(false);
            root.Add(curtain);
            skip.Focus();
            var preview = source.Q("cut-preview");
            if (preview != null) preview.style.display = DisplayStyle.Flex;
            var cutting = MotionProfile.Load(StudioMotion.Cut);
            var attaching = MotionProfile.Load(StudioMotion.Attach);
            float begin = Time.realtimeSinceStartup;
            curtain.schedule.Execute(Tick).Every(16);
            if (size.x > 0 && size.y > 0) Tick();

            void Finish()
            {
                if (curtain.parent == null) return;
                curtain.RemoveFromHierarchy();
                frame.SetEnabled(true);
                frame.RemoveFromClassList("cut-blocked");
                done();
            }

            void Tick()
            {
                float time = Time.realtimeSinceStartup - begin;
                if (time >= cutting.Total + attaching.Total) { Finish(); return; }
                bool flying = time >= cutting.Total;
                scissors.style.display = flying ? DisplayStyle.None : DisplayStyle.Flex;
                piece.style.display = flying ? DisplayStyle.Flex : DisplayStyle.None;
                if (!flying)
                {
                    float left = length * cutting.Sample(time);
                    for (int i = 0; i < points.Length; i++)
                    {
                        Vector2 a = points[i], b = points[(i + 1) % points.Length];
                        float distance = Vector2.Distance(a, b);
                        if (distance > 0 && left <= distance)
                        {
                            Place(scissors, start + Vector2.Lerp(a, b, left / distance), post.Kind == ScrapKind.Text ? new Vector2(36, 28) : new Vector2(50, 40));
                            scissors.style.rotate = new Rotate(Angle.Degrees(Vector2.SignedAngle(Vector2.right, b - a)));
                            break;
                        }
                        left -= distance;
                    }
                    return;
                }
                if (preview != null) preview.style.display = DisplayStyle.None;
                source.image = post.Kind == ScrapKind.Text ? null : cut?.hole;
                source.EnableInClassList("scrap-hole", post.Kind == ScrapKind.Text || cut == null || !cut.hole);
                float t = attaching.Sample(time - cutting.Total);
                var bounds = destination.ChangeCoordinatesTo(root, destination.contentRect);
                var center = Vector2.Lerp(origin, bounds.center, t) + attaching.Position(StudioMotion.Attach, t);
                var stretch = MotionProfile.Stretch(StudioMotion.Attach, t);
                Place(piece, center, Vector2.Scale(Vector2.Lerp(max - min, bounds.size, t), stretch));
                piece.style.rotate = new Rotate(Angle.Degrees(attaching.Rotation(StudioMotion.Attach, t)));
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
