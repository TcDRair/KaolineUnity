using System;

namespace Kaoline
{
    [Serializable]
    internal sealed class StageSaveData
    {
        public int saveVersion;
        public string stageId, version, selectedLetter, page, post;
        public bool published, evening, emojiGuideSeen;
        public string[] scraps, symbols, comments, replies, witnessed;
        public string[] recentFaces;
        public string playerNickname;
        public bool firstPlay;
        public string[] seenTutorials;
    }
}
