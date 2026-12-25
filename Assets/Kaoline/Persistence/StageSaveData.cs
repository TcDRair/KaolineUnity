using System;

namespace Kaoline
{
    // Field names are part of the original P3 JSON format. Missing saveVersion means revision 0.
    [Serializable]
    internal sealed class StageSaveData
    {
        public int saveVersion;
        public string stageId, version, first, second, missed, selectedLetter, page, post;
        public bool published, evening;
        public string[] symbols, comments, replies;
    }
}
