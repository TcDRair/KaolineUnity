using System;
using System.Linq;
using UnityEngine;

namespace Kaoline
{
    [Serializable]
    public sealed class ScenePreviewConfig
    {
        public enum StartScreen { Title, Day, Night }
        public StartScreen screen;
        [Min(1)] public int day = 1;
        [Tooltip("등록 전 스테이지를 시험할 때만 연결합니다.")] public StageAsset draft;
        [Min(0)] public int followers;
        [Range(0, 100)] public int suspicion;
        public bool special;
        public bool alternateLayout;
        public bool showGuide;

        internal GameSession Start(StageCatalog catalog)
        {
            if (screen == StartScreen.Title) return null;
            var stage = draft ? draft.CreateDefinition() : catalog.OnDay(day);
            if (stage == null) throw new FormatException($"등록되지 않은 날짜입니다. {day}일");
            if (draft) StageCatalog.ValidateStage(stage, StageCatalog.Read<WordIndex>("WordIndex"));
            if (alternateLayout)
            {
                // Catalog definitions may be shared with later plays. Override only the preview copy.
                var copy = JsonUtility.FromJson<StageDefinition>(JsonUtility.ToJson(stage));
                copy.artwork = stage.artwork;
                for (int i = 0; i < copy.posts.Length; i++)
                {
                    copy.posts[i].cut = stage.posts[i].cut;
                    for (int j = 0; j < (stage.posts[i].clues?.Length ?? 0); j++)
                        copy.posts[i].clues[j].cut = stage.posts[i].clues[j].cut;
                }
                stage = copy;
                stage.theme = "layout-test";
            }
            var run = new StageRun(stage, null, preview: this);
            foreach (var earlier in catalog.Stages)
            {
                if (earlier.day >= stage.day) continue;
                foreach (var msg in earlier.posts.Cast<Message>().Concat(earlier.letters))
                    run.Witness(msg);
            }
            var reader = new ReaderNavigation(stage.letters[0]);
            if (screen == StartScreen.Night)
            {
                foreach (var clue in stage.trend.clueIds) run.AddScrap(clue);
                run.PublishSymbols(Array.Empty<string>());
                run.OpenEvening();
                run.SetPreviewStats(this);
                reader.Navigate(Page.Letter);
            }
            return new GameSession(run, reader);
        }
    }
}
