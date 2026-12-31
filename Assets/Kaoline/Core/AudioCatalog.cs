using UnityEngine;

namespace Kaoline
{
    internal enum Bgm { Title, Opening, DayNormal, NightNormal, DaySpecial, NightSpecial, Ending }
    internal enum Sfx { Click, WindowOpen, WindowClose, Scrap, JudgeMatch, JudgeWrong, FollowerUp, FollowerDown, PhaseSwitch, DayTear, KaomojiSelect }

    [CreateAssetMenu(menuName = "Kaoline/Audio Catalog")]
    public sealed class AudioCatalog : ScriptableObject
    {
        [Min(0)] public float crossfadeSeconds = .45f;

        [Header("배경음악")]
        public AudioClip Title;
        public AudioClip Opening;
        public AudioClip DayNormal;
        public AudioClip NightNormal;
        public AudioClip DaySpecial;
        public AudioClip NightSpecial;
        public AudioClip Ending;

        internal AudioClip Resolve(Bgm cue) => cue switch
        {
            Bgm.Title => Title,
            Bgm.Opening => Opening,
            Bgm.DayNormal => DayNormal,
            Bgm.NightNormal => NightNormal,
            Bgm.DaySpecial => DaySpecial,
            Bgm.NightSpecial => NightSpecial,
            Bgm.Ending => Ending,
            _ => throw new System.ArgumentOutOfRangeException(nameof(cue))
        };

        [Header("효과음")]
        public AudioClip Click;
        public AudioClip WindowOpen;
        public AudioClip WindowClose;
        public AudioClip Scrap;
        public AudioClip JudgeMatch;
        public AudioClip JudgeWrong;
        public AudioClip FollowerUp;
        public AudioClip FollowerDown;
        public AudioClip PhaseSwitch;
        public AudioClip DayTear;
        public AudioClip KaomojiSelect;

        internal AudioClip Resolve(Sfx cue) => cue switch
        {
            Sfx.Click => Click,
            Sfx.WindowOpen => WindowOpen,
            Sfx.WindowClose => WindowClose,
            Sfx.Scrap => Scrap,
            Sfx.JudgeMatch => JudgeMatch,
            Sfx.JudgeWrong => JudgeWrong,
            Sfx.FollowerUp => FollowerUp,
            Sfx.FollowerDown => FollowerDown,
            Sfx.PhaseSwitch => PhaseSwitch,
            Sfx.DayTear => DayTear,
            Sfx.KaomojiSelect => KaomojiSelect,
            _ => throw new System.ArgumentOutOfRangeException(nameof(cue))
        };
    }
}
