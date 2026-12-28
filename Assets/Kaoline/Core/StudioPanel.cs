using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    [DisallowMultipleComponent]
    public sealed class StudioPanel : MonoBehaviour
    {
        public StudioManager studio;
        public VisualTreeAsset source;
        public StyleSheet style;
        public string element;
        public string view;
        public VisualElement Target => studio.document.rootVisualElement.Q(element);
    }
}
