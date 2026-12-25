using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class DraftView
    {
        public static VisualElement Build(VisualElement inputs, Button photo, System.Action back)
        {
            var panel = ReaderView.SplitWindow(out var columns, back);
            var left = Box("writing");
            var article = ReaderView.ReaderScroll();
            article.Add(inputs.Q("symbols"));
            article.Add(photo);
            inputs.Q("meaning").style.display = DisplayStyle.None;
            left.Add(article);
            left.Add(inputs.Q("submit-face"));
            inputs.Q<Button>("undo-symbol").text = "끝 기호 지우기";
            columns.Add(left);
            columns.Add(inputs);
            return panel;
        }
    }
}
