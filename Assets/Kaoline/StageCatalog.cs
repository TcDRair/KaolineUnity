using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kaoline
{
    [Serializable]
    public sealed class StageCatalog
    {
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

        public static StageCatalog Load()
        {
            var catalog = Read<StageCatalog>("StageList");
            var words = Read<WordIndex>("WordIndex");
            if (catalog.resources == null || catalog.resources.Length == 0)
                throw new FormatException("StageList.resources에 PuddingPilot 같은 리소스 이름을 추가하세요.");
            var stages = new List<StageDefinition>();
            foreach (var name in catalog.resources)
            {
                var stage = Read<StageDefinition>(name);
                StageValidator.Check(stage, words, path => Resources.Load<Texture2D>("Kaoline/" + path) != null);
                if (stages.Any(other => other.id == stage.id || other.order == stage.order))
                    throw new FormatException($"{name}의 id 및 order는 각각 고유해야 합니다. 예시 pudding-new, 3");
                stages.Add(stage);
            }
            catalog.Stages = stages.OrderBy(stage => stage.order).ToArray();
            if (catalog.Default == null)
                throw new FormatException("StageList.primary에 등록된 ID를 지정하세요. 예시 pudding-pilot");
            return catalog;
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
