using System;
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
    }
}
