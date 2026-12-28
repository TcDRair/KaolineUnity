using System;

namespace Kaoline
{
    [Serializable]
    internal sealed class StageSaveData
    {
        public int saveVersion;
        public string stageId, version, selectedLetter, page, post;
        public bool published, evening;
        public string[] scraps, symbols, comments, replies, witnessed;
    }
}
