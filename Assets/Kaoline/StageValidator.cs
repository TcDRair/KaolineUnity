using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Kaoline
{
    public static class StageValidator
    {
        public static void Check(PuddingStage stage, WordIndex words, Func<string, bool> hasArt)
        {
            void Require(bool valid, string path, string example)
            {
                if (!valid)
                    throw new FormatException($"[{stage.id ?? "stage"}] {path} 오류. {example}");
            }

            void Required(string value, string path) =>
                Require(!string.IsNullOrWhiteSpace(value), path, "빈 값을 실제 내용으로 채우세요.");

            void Time(string time, string path) =>
                Require(DateTime.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
                    path, "24시간 형식으로 입력하세요. 예시 09:05");

            void Picture(string key, string path)
            {
                Required(key, path);
                Require(hasArt("Media/" + key), path, $"Media/{key}.png를 추가하거나 기존 키로 교체하세요.");
            }

            void Words(string key, string body, string path)
            {
                Required(key, path);
                Required(body, path + " (body)");
                var entries = words.entries?.Where(entry => entry != null && entry.key == key).ToArray();
                Require(entries?.Length == 1 && entries[0].body == body && hasArt("Words/" + key), path,
                    $"WordIndex의 {key} 원문과 Words/{key}.png를 대조하세요.");
            }

            Require(!string.IsNullOrWhiteSpace(stage.id), "id", "고유한 이름을 지정하세요. 예시 pudding-original");
            Required(stage.title, "title");
            Required(stage.version, "version");
            Required(stage.account, "account");
            Require(stage.day > 0 && stage.order > 0, "day/order", "1 이상의 번호를 입력하세요.");
            Require(stage.theme == "twitter", "theme", "지원하는 값은 twitter입니다.");
            Require(stage.IsPilot || stage.rules == "classic-v1", "rules", "classic-v1 또는 pilot-v1을 지정하세요.");
            Time(stage.uploadTime, "uploadTime");
            var scores = stage.rewards;
            Require(scores?.upload != null && scores.miss != null && scores.superReply != null &&
                scores.goodReply != null && scores.wrongReply != null, "rewards", "업로드와 답장 등급별 보상을 입력하세요.");
            Require(stage.posts?.Length >= 2, "posts", "서로 다른 게시물 2개 이상이 필요합니다.");
            Require(stage.faces?.Length > 0, "faces", "SMILE 같은 기호를 등록하세요.");
            int count = stage.IsPilot ? 5 : 1;
            Require(stage.letters?.Length == count, "letters", $"이 규칙에는 댓글 {count}개가 필요합니다.");

            var ids = new HashSet<string>();
            void Id(string id, string path)
            {
                Require(!string.IsNullOrWhiteSpace(id) && id == id.Trim() && ids.Add(id), path + ".id",
                    "공백이나 중복이 없는 ID를 지정하세요. 예시 T108");
            }

            var postIds = new HashSet<string>();
            for (int i = 0; i < stage.posts.Length; i++)
            {
                Id(stage.posts[i]?.id, $"posts[{i}]");
                postIds.Add(stage.posts[i].id);
            }

            void MessageFields(Message row, string path, bool needsLink)
            {
                Time(row.time, path + ".time");
                Required(row.author, path + ".author");
                Picture(row.media, path + ".media");
                Words(row.words, row.body, path + ".words");
                if (needsLink || !string.IsNullOrEmpty(row.link))
                    Require(row.link != row.id && postIds.Contains(row.link), path + ".link",
                        "자기 자신을 제외한 게시물 ID를 지정하세요. 예시 " + stage.posts[0].id);
            }

            for (int i = 0; i < stage.posts.Length; i++)
                MessageFields(stage.posts[i], $"posts[{i}]", stage.posts[i].reply);
            for (int i = 0; i < stage.faces.Length; i++)
            {
                var face = stage.faces[i];
                string path = $"faces[{i}]";
                Id(face?.id, path);
                Words(face.words, face.body, path + ".words");
                Required(face.tone, path + ".tone");
            }

            void Candidates(string[] keys, string path, bool allowEmoji, HashSet<string> seen)
            {
                Require(keys != null, path, "후보 배열을 지정하세요. 예시 [\"SMILE\"]");
                foreach (var key in keys)
                {
                    var face = stage.FindFace(key);
                    Require(face != null && (allowEmoji || !face.emoji) && seen.Add(key), path,
                        $"{key} 후보를 확인하세요. 등록된 기호를 한 등급에 한 번만 지정하세요.");
                }
            }

            var trend = stage.trend;
            Require(trend != null, "trend", "정답 조합을 하나 지정하세요.");
            Required(trend.title, "trend.title");
            Require(postIds.Contains(trend.basePost) && postIds.Contains(trend.attachedPost) &&
                trend.basePost != trend.attachedPost, "trend.basePost/attachedPost", "서로 다른 게시물 ID 두 개를 지정하세요.");
            Words(trend.responseWords, trend.response, "trend.responseWords");
            if (!string.IsNullOrEmpty(trend.wrongPost))
            {
                Require(postIds.Contains(trend.wrongPost) && trend.wrongPost != trend.attachedPost &&
                    trend.wrongPost != trend.basePost, "trend.wrongPost", "정답 조합과 겹치지 않는 글을 지정하세요.");
                Words(trend.wrongWords, trend.wrongResponse, "trend.wrongWords");
            }
            Candidates(trend.accepted, "trend.accepted", stage.IsPilot, new HashSet<string>());

            void ReactionFields(Reaction reaction, string path)
            {
                Required(reaction?.text, path + ".text");
                if (!string.IsNullOrEmpty(reaction.media))
                    Picture(reaction.media, path + ".media");
            }

            for (int i = 0; i < count; i++)
            {
                var letter = stage.letters[i];
                string path = $"letters[{i}]";
                Id(letter?.id, path);
                MessageFields(letter, path, true);
                int n = letter.best?.Length ?? 0;
                Require(stage.IsPilot ? n == 2 || n == 3 : n == 1, path + ".best",
                    stage.IsPilot ? "슈퍼 정답 2~3개를 지정하세요." : "슈퍼 정답 1개를 지정하세요.");
                var seen = new HashSet<string>();
                Candidates(letter.best, path + ".best", false, seen);
                Candidates(letter.good, path + ".good", false, seen);
                ReactionFields(letter.superReaction, path + ".superReaction");
                ReactionFields(letter.goodReaction, path + ".goodReaction");
                ReactionFields(letter.wrongReaction, path + ".wrongReaction");
            }
        }
    }
}
