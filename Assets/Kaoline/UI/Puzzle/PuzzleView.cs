using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class PuzzleView
    {
        public static void Refresh(VisualElement puzzle, StageArt art, ScrapSelection scraps,
            System.Action hide, System.Action<int> remove)
        {
            puzzle.Clear();
            var bar = Box("window-bar");
            bar.Add(Text("트렌드 파악", "bar-title"));
            var tools = Box("window-tools");
            void Tool(string glyph, string label, System.Action action, string name)
            {
                var button = Control(glyph, action, "window-tool", name);
                button.tooltip = label;
                tools.Add(button);
            }
            Tool("─", "최소화", hide, "puzzle-minimize");
            Tool("×", "창 닫기", hide, "puzzle-close");
            bar.Add(tools);
            puzzle.Add(bar);
            puzzle.Add(Text($"단서 {scraps.Required}개를 스크랩하세요", "puzzle-guide"));
            if (scraps.State == ScrapState.Empty)
                puzzle.Add(Text("가려진 글은 창 위쪽을 끌어 옮기거나\nSNS 오른쪽 아래를 끌어 넓혀 보세요.", "scrap-help", "scrap-help"));
            var slots = new ScrollView(ScrollViewMode.Vertical) { name = "scrap-slots" };
            slots.AddToClassList("scrap-slots");
            puzzle.Add(slots);
            int count = scraps.Items.Count;
            for (int i = 0; i < scraps.Required; i++)
                Slot(i + 1, i < count ? scraps.Items[i] : null);
            if (count > 0)
                slots.schedule.Execute(() => slots.ScrollTo(slots.ElementAt(count - 1)));
            string progress = $"{count} / {scraps.Required}";
            if (scraps.State == ScrapState.Matched) progress = "트렌드 발견!";
            if (scraps.State == ScrapState.Miss) progress += " · 취소 후 재선택";
            puzzle.Add(Text(progress, "puzzle-result", "puzzle-result"));

            void Slot(int number, Post post)
            {
                var slot = Box("scrap-slot");
                slot.name = "scrap-" + number;
                slot.Add(Text("스크랩 " + number, "meta"));
                if (post == null)
                    slot.Add(Text("＋", "slot-empty"));
                else
                {
                    slot.Add(Text(post.author + "  ·  " + post.time, "author"));
                    slot.Add(art.Picture("Words/" + post.words, "slot-words"));
                    slot.Add(Control("스크랩 취소", () => remove(number), "quiet", "remove-scrap-" + number));
                }
                slots.Add(slot);
            }
        }
    }
}
