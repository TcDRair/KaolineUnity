using System;
using UnityEngine;

namespace Kaoline
{
    [CreateAssetMenu(menuName = "Kaoline/Face Library")]
    public sealed class FaceLibrary : ScriptableObject
    {
        public Face[] faces = Array.Empty<Face>();
    }
}
