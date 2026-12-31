using UnityEngine;

namespace Kaoline
{
    public sealed class CharacterPortraits : ScriptableObject
    {
        [Header("기본 표정")]
        public Texture2D day, night;
        [Header("스크랩 조합")]
        public Texture2D match, miss;
        [Header("밤 답장")]
        public Texture2D super, good, wrong;

        internal Texture2D Resolve(bool evening, Judgment grade, bool? combination)
        {
            var reaction = combination.HasValue ? (combination.Value ? match : miss) : grade switch
            {
                Judgment.Super => super,
                Judgment.Good => good,
                Judgment.Wrong => wrong,
                _ => null
            };
            return reaction ? reaction : evening && night ? night : day;
        }
    }
}
