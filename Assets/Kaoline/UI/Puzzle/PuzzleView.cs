using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class PuzzleView
    {
        public static void Refresh(VisualElement puzzle, StageArt art, ScrapSelection scraps,
            System.Action hide, System.Action maximize, System.Action<int> remove)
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
            Tool("□", "확대 / 복원", maximize, "puzzle-maximize");
            Tool("×", "창 닫기", hide, "puzzle-close");
            bar.Add(tools);
            puzzle.Add(bar);
            puzzle.Add(Text("트렌드 캐치 · 두 글을 스크랩하세요", "puzzle-guide"));
            Slot(1, scraps.First);
            Slot(2, scraps.Second);
            Slot(3, null);
            puzzle.Add(Text(scraps.State == ScrapState.Matched ? "트렌드 발견!" : scraps.Second != null ? "2 / 2 · 스크랩 취소 후 재선택" :
                scraps.First == null ? "0 / 2" : "1 / 2", "puzzle-result", "puzzle-result"));

            void Slot(int number, Post post)
            {
                var slot = Box("scrap-slot");
                slot.name = "scrap-" + number;
                slot.Add(Text("스크랩 " + number, "meta"));
                if (post == null)
                    slot.Add(Text(number == 3 ? "잠김" : "＋", "slot-empty"));
                else
                {
                    slot.Add(Text(post.author + "  ·  " + post.time, "author"));
                    slot.Add(art.Picture("Words/" + post.words, "slot-words"));
                    slot.Add(Control("스크랩 취소", () => remove(number), "quiet", "remove-scrap-" + number));
                }
                slot.SetEnabled(number != 3);
                puzzle.Add(slot);
            }
        }
    }
}
