#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    // Never serialized into a scene or passed to Play Mode.
    internal sealed class PanelSample
    {
        internal bool hasSave, bonus, night;
        internal bool success = true;
        internal int currentDay = 1, selectedDay = 1;
        internal int tutorial;
        internal int followers, suspicion;
        internal float scroll, time;
        internal string pieceId;
        internal NightOutcome outcome = NightOutcome.Good;
        internal StageAsset stage;
    }

    internal sealed partial class DesktopController
    {
        internal void ScrubSummary(float time)
        {
            var page = root.Q("day-summary")?.Q(className: "art-TearFront");
            if (page != null) PositionPage(page, MotionProfile.Load(StudioMotion.Tear), time);
        }

        internal void Preview(GameSession sample, string view, PanelSample panel = null)
        {
            if (Application.isPlaying) throw new InvalidOperationException();
            overlay.Close(false);
            if (sample == null) { DesktopTitle(panel?.hasSave == true); return; }
            var data = sample.Run;
            var definition = data.Stage;
            if (view == "Calendar")
            {
                Wallpaper(false);
                CalendarView.Show(root, art, catalog, Array.Empty<StageRun>(), data, () => {}, () => {},
                    panel?.currentDay ?? 0, panel?.selectedDay ?? 0);
                return;
            }
            bool draft = view == "Draft" || view == "EmojiGuide";
            if (view == "Filled" && panel?.pieceId != null)
                data.AddScrap(panel.pieceId);
            else if (view == "Filled" || view == "Match" || draft || view == "Upload")
                foreach (var id in definition.trend.clueIds) data.AddScrap(id);
            if (view == "Miss")
            {
                foreach (var post in definition.posts)
                    for (int i = 0; i < post.PieceCount; i++)
                        if (!definition.trend.clueIds.Contains(post.Piece(i).id)) data.AddScrap(post.Piece(i).id);
                foreach (var id in definition.trend.clueIds) data.AddScrap(id);
                if (panel == null && data.Scraps.State != ScrapState.Miss) throw new FormatException("이 스테이지에는 오답 조합이 없습니다.");
            }
            if (draft) sample.Reader.Navigate(Page.Draft);
            if (view == "Replies" || view == "Summary" || view == "Ending" || view == "Special")
            {
                foreach (var letter in data.Upload.Comments)
                {
                    var face = definition.faces.First(f => !f.emoji && data.Available(f));
                    data.Reply(letter.id, face.id);
                }
            }
            if (view == "Upload" && panel?.bonus == true)
            {
                foreach (var post in definition.posts) data.Witness(post);
                var symbol = data.Topic.accepted.Select(definition.FindFace).FirstOrDefault(data.Available);
                if (symbol != null) sample.Reader.Draft.Add(symbol.id);
            }
            Play(sample);
            if (view == "MoveGuide") TutorialGuide.PreviewMove(root.Q("desktop-frame"));
            if (panel?.scroll > 0)
            {
                var feed = timeline.Scroll;
                var ratio = panel.scroll;
                void SetScroll() => feed.scrollOffset = new Vector2(0,
                    Mathf.Max(0,feed.contentContainer.layout.height - feed.contentViewport.layout.height) * ratio);
                feed.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => SetScroll());
                feed.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => SetScroll());
                feed.schedule.Execute(SetScroll);
            }
            switch (view)
            {
                case "Match": case "Miss": ShowJudgment(view == "Match"); break;
                case "Settings": Options(true); break;
                case "Upload": Publish(); break;
                case "Photo":
                    var pic = definition.posts.SelectMany(p => Enumerable.Range(0,p.PieceCount).Select(i => p.Piece(i)))
                        .FirstOrDefault(p => p.Kind == ScrapKind.Image);
                    if (pic != null) posts.ShowPhoto(pic.media);
                    break;
                case "Summary":
                    var history = new List<StageRun> {data};
                    Wallpaper(false);
                    CalendarView.Show(root, art, catalog, history, null, () => {}, () => {});
                    ShowSummary(history, data, data.Stage.day + 1, panel?.time);
                    break;
                case "Special": case "Ending":
                    NightScene.Show(root, art, overlay, data, panel?.outcome ?? (view == "Special" ? NightOutcome.Special : NightOutcome.Good), () => {});
                    break;
            }
        }
    }
}
#endif
