using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kaoline
{
    [Serializable]
    public sealed class StageCatalog
    {
        public int calendarDays;
        public int followerGoal; // Zero means the campaign target is still unset.
        public string primary;
        public string[] resources;
        public StageDefinition[] Stages { get; private set; }
        public StageDefinition Default => Find(primary);
        public StageDefinition Find(string id) => Array.Find(Stages, stage => stage.id == id);

        public static T Read<T>(string name) where T : class
        {
            var asset = Resources.Load<TextAsset>("Kaoline/" + name);
            if (!asset)
                throw new FormatException($"{name} 파일이 없습니다. Resources/Kaoline/{name}.json 경로를 확인하세요.");
            try
            {
                return JsonUtility.FromJson<T>(asset.text) ?? throw new FormatException($"{name} 내용이 비어 있습니다.");
            }
            catch (ArgumentException ex)
            {
                throw new FormatException($"{name} JSON의 따옴표와 쉼표를 확인하세요. {ex.Message}", ex);
            }
        }

        public static StageCatalog Load(string list = "StageList")
        {
            var catalog = Read<StageCatalog>(list);
            var campaign = list == "StageList" ? Resources.Load<CampaignStages>("Kaoline/Campaign") : null;
            if (campaign)
            {
                catalog.Initialize(campaign.stages.Select(asset => asset ? asset.CreateDefinition()
                    : throw new FormatException("캠페인의 스테이지 참조가 끊겼습니다.")));
                return catalog;
            }
            if (catalog.resources == null || catalog.resources.Length == 0)
                throw new FormatException("StageList.resources에 스테이지 리소스를 추가하세요.");
            catalog.Initialize(catalog.resources.Select(LoadStage));
            return catalog;
        }

        private static StageDefinition LoadStage(string name)
        {
            var asset = Resources.Load<StageAsset>("Kaoline/" + name);
            if (!asset) return Read<StageDefinition>(name);
            if (Resources.Load<TextAsset>("Kaoline/" + name))
                throw new FormatException($"{name}: JSON과 StageAsset의 리소스 이름을 구분하세요.");
            return asset.CreateDefinition();
        }

        public StageDefinition OnDay(int day) => Array.Find(Stages, stage => stage.day == day);

        public static void ValidateStage(StageDefinition stage, WordIndex words)
        {
            StageValidator.Check(stage, words, path => stage.artwork?.ContainsKey(path) == true ||
                Resources.Load<Texture2D>("Kaoline/" + path) != null);
            foreach (var letter in stage.letters)
            {
                if (letter.cropLeft == 0) continue;
                var image = stage.ResolveArt("Words/" + letter.words);
                if (letter.cropLeft >= image.width)
                    throw new FormatException($"[{stage.id}] {letter.id}.cropLeft가 이미지 폭 이상입니다.");
            }
        }

        internal void Initialize(IEnumerable<StageDefinition> definitions)
        {
            if (followerGoal < 0) throw new FormatException("StageList.followerGoal은 음수일 수 없습니다.");
            if (calendarDays <= 0)
                throw new FormatException("StageList.calendarDays에 진행 일수를 지정하세요.");
            var words = Read<WordIndex>("WordIndex");
            var stages = new List<StageDefinition>();
            var ids = new HashSet<string>();
            var orders = new HashSet<int>();
            var days = new HashSet<int>();
            foreach (var stage in definitions)
            {
                ValidateStage(stage, words);
                if (!ids.Add(stage.id)) throw new FormatException($"[{stage.id}] id 중복");
                if (!orders.Add(stage.order)) throw new FormatException($"[{stage.id}] order 중복");
                if (stage.day > calendarDays || !days.Add(stage.day))
                    throw new FormatException($"[{stage.id}] day는 1~{calendarDays} 범위에서 고유해야 합니다.");
                stages.Add(stage);
            }
            Stages = stages.OrderBy(stage => stage.order).ToArray();
            if (Default == null)
                throw new FormatException("StageList.primary에 등록된 ID를 지정하세요.");
        }
    }

    [Serializable]
    public sealed class WordIndex
    {
        public WordEntry[] entries;
    }

    [Serializable]
    public sealed class WordEntry
    {
        public string key, body, sha256;
    }
}
