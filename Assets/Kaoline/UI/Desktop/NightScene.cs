using System;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class NightScene
    {
        internal static bool IsEnding(NightOutcome outcome) =>
            outcome == NightOutcome.Bad || outcome == NightOutcome.Good || outcome == NightOutcome.Normal;

        internal static string Title(NightOutcome outcome) => outcome switch
        {
            NightOutcome.Bad => "배드 엔딩",
            NightOutcome.Good => "굿 엔딩",
            NightOutcome.Normal => "노멀 엔딩",
            NightOutcome.Special => "낯선 알림",
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };

        internal static void Show(VisualElement root, StageArt art, Overlay overlay, StageRun day, NightOutcome outcome, Action close)
        {
            root.Clear();
            bool special = outcome == NightOutcome.Special;
            var screen = art.Panels.Content("EndingScreen");
            screen.name = special ? "route-intro" : "ending-screen";
            var card = screen.Q(className: "night-card");
            card.Add(Text($"{day.Stage.day}일차  ·  {day.PlayerAccount}", "night-date"));
            var icon = outcome switch
            {
                NightOutcome.Good => "star",
                NightOutcome.Normal => "moon",
                _ => "eye"
            };
            card.Add(art.Picture("Desk/" + icon, "night-icon"));
            card.Add(Text(Title(outcome), "night-title", "night-title"));
            var message = Text(outcome switch
            {
                NightOutcome.Bad => "계정에 더 이상 접속할 수 없습니다.",
                NightOutcome.Good => "목표한 만큼의 팔로워가 모였습니다.",
                NightOutcome.Normal => "마지막 게시물이 기록에 남았습니다.",
                _ => "새 알림이 도착했습니다."
            }, "night-message", "night-message");
            card.Add(message);
            if (!special)
                card.Add(Text($"팔로워 {day.Followers}    ·    의심도 {day.Suspicion}", "night-date"));
            var posts = new PostView(day, art, true, overlay);
            var last = day.Stage.FindLetter(day.ReplyOrder[day.ReplyOrder.Count - 1]);
            card.Add(posts.ReactionView(last));
            var next = Control(special ? "알림 열기" : "기록 보기", null, "primary", "scene-next");
            bool opened = false;
            next.clicked += () =>
            {
                if (!special || opened) { close(); return; }
                opened = true;
                message.text = "누군가 내 게시물을 지켜보고 있다.";
                next.text = "달력으로";
                card.AddToClassList("opened");
            };
            card.Add(next);
            screen.Add(card);
            root.Add(screen);
            next.Focus();
        }
    }
}
