using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class ReaderView
    {
        public static VisualElement SplitWindow(out VisualElement columns, System.Action back, string progress = null)
        {
            var panel = Box("panel reader split-window");
            var heading = Box("reader-heading");
            if (progress != null) heading.Add(Text(progress, "author", "thread-heading"));
            heading.Add(Control("홈 피드", back, "quiet", "back-to-feed"));
            panel.Add(heading);
            columns = Box("desk-columns");
            panel.Add(columns);
            return panel;
        }

        public static ScrollView ReaderScroll()
        {
            var scroll = new ScrollView { name = "reader", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("reader-scroll");
            return scroll;
        }

        public static void Reveal(VisualElement item)
        {
            // Wait for the newly attached composer or verdict to have real bounds before scrolling.
            item.RegisterCallbackOnce<GeometryChangedEvent>(_ =>
            {
                item.schedule.Execute(() => item.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(item));
            });
        }
    }
}
