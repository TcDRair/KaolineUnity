using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.UIElements;

namespace Kaoline
{
    internal static class Ui
    {
        internal static VisualElement Box(string classes)
        {
            var element = new VisualElement();
            AddClasses(element, classes);
            return element;
        }

        internal static Label Text(string value, string classes, string name = null)
        {
            var label = new Label(value) { name = name, pickingMode = PickingMode.Ignore };
            AddClasses(label, classes);
            return label;
        }

        internal static Button Control(string title, Action click, string classes, string name = null)
        {
            var button = new Button(click) { text = title, name = name };
            button.AddToClassList("control");
            AddClasses(button, classes);
            return button;
        }

        internal static void AddClasses(VisualElement element, string names)
        {
            foreach (var name in names.Split(' '))
                element.AddToClassList(name);
        }

        // UI Toolkit wraps Korean by syllable; measure and insert newlines at word spaces instead.
        internal static void BindWordWrap(Label label, string source)
        {
            label.userData = source ?? "";
            label.text = source ?? "";
            void Reflow()
            {
                if (label.panel == null) return;
                float width = label.contentRect.width;
                if (width <= 16f) return;
                string raw = label.userData as string ?? "";
                string wrapped = WrapWords(label, raw, width - 2f);
                if (label.text != wrapped) label.text = wrapped;
            }
            label.RegisterCallback<GeometryChangedEvent>(_ => Reflow());
            label.RegisterCallback<AttachToPanelEvent>(_ => label.schedule.Execute(Reflow));
        }

        internal static void SetWrappedText(Label label, string source)
        {
            label.userData = source ?? "";
            label.text = source ?? "";
            if (label.panel != null && label.contentRect.width > 16f)
                label.text = WrapWords(label, source ?? "", label.contentRect.width - 2f);
        }

        private static string WrapWords(Label label, string raw, float maxWidth)
        {
            if (string.IsNullOrEmpty(raw) || maxWidth <= 16f) return raw;
            var paragraphs = raw.Split('\n');
            var output = new StringBuilder(raw.Length + 8);
            for (int p = 0; p < paragraphs.Length; p++)
            {
                if (p > 0) output.Append('\n');
                var tokens = SplitWordsPreservingTags(paragraphs[p]);
                var line = new StringBuilder();
                for (int i = 0; i < tokens.Count; i++)
                {
                    string word = tokens[i];
                    if (line.Length == 0)
                    {
                        line.Append(word);
                        continue;
                    }
                    string candidate = line + " " + word;
                    float measured = label.MeasureTextSize(candidate, 0, VisualElement.MeasureMode.Undefined,
                        0, VisualElement.MeasureMode.Undefined).x;
                    if (measured <= maxWidth)
                    {
                        line.Append(' ').Append(word);
                    }
                    else
                    {
                        output.Append(line).Append('\n');
                        line.Clear();
                        line.Append(word);
                    }
                }
                output.Append(line);
            }
            return output.ToString();
        }

        private static List<string> SplitWordsPreservingTags(string paragraph)
        {
            var words = new List<string>();
            var current = new StringBuilder();
            bool inTag = false;
            foreach (char c in paragraph)
            {
                if (c == '<') inTag = true;
                else if (c == '>') inTag = false;
                if (c == ' ' && !inTag)
                {
                    if (current.Length > 0)
                    {
                        words.Add(current.ToString());
                        current.Clear();
                    }
                    continue;
                }
                current.Append(c);
            }
            if (current.Length > 0) words.Add(current.ToString());
            return words;
        }
    }
}
