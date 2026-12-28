using UnityEngine;

namespace Kaoline
{
    public sealed class StudioTools : MonoBehaviour
    {
        public enum Section { Interface, Stages, Motion }
        public Section section;
        public StudioManager studio;
    }
}
