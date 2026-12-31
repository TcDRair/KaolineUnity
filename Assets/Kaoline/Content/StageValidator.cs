using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Kaoline
{
    public static class StageValidator
    {
        public static void Check(StageDefinition stage, WordIndex words, Func<string, bool> hasArt)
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

            Require(!string.IsNullOrWhiteSpace(stage.id), "id", "고유한 이름을 지정하세요. 예시 episode-01");
            Required(stage.title, "title");
            Required(stage.version, "version");
            Required(stage.account, "account");
            Require(stage.day > 0 && stage.order > 0, "day/order", "1 이상의 번호를 입력하세요.");
            var layout = SnsLayout.Find(stage.theme);
            Require(layout != null, "theme", $"등록되지 않은 SNS: {stage.theme}");
            layout.Validate();
            Require(stage.rules == "pilot-v1", "rules", "pilot-v1을 지정하세요.");
            Picture(stage.avatar, "avatar");
            Time(stage.uploadTime, "uploadTime");
            var scores = stage.rewards;
            Require(scores?.upload != null && scores.superReply != null &&
                scores.goodReply != null && scores.wrongReply != null, "rewards", "업로드와 답장 등급별 보상을 입력하세요.");
            Require(stage.posts?.Length > 0, "posts", "게시물을 하나 이상 지정하세요.");
            Require(stage.faces?.Length > 0, "faces", "SMILE 같은 기호를 등록하세요.");
            int count = stage.commentCount;
            Require(count > 0, "commentCount", "1 이상의 댓글 수를 설정하세요.");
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
                if (row.reveals != null)
                    foreach (string key in row.reveals)
                        Require(stage.faces.Any(face => face?.id == key && face != null), path + ".reveals", $"미등록 기호 {key}");
                Required(row.author, path + ".author");
                Picture(row.avatar, path + ".avatar");
                if (!string.IsNullOrEmpty(row.media))
                    Picture(row.media, path + ".media");
                Words(row.words, row.body, path + ".words");
                if (needsLink || !string.IsNullOrEmpty(row.link))
                    Require(row.link != row.id && postIds.Contains(row.link), path + ".link",
                        "자기 자신을 제외한 게시물 ID를 지정하세요. 예시 " + stage.posts[0].id);
            }

            TextTokenScanner scanner = null;
            for (int i = 0; i < stage.posts.Length; i++)
            {
                var post = stage.posts[i];
                MessageFields(post, $"posts[{i}]", post.reply);
                if (!post.reply && !string.IsNullOrEmpty(post.link))
                {
                    var source = stage.FindPost(post.link);
                    Require(post.quoteCommentIndex >= -1 && post.quoteCommentIndex < (source.comments?.Length ?? 0),
                        $"posts[{i}].quoteCommentIndex", "본문은 -1, 댓글은 0부터 인용할 수 있습니다.");
                }
                if ((post.clues == null || post.clues.Length == 0) && post.cut?.usePhoto == true)
                    Picture(post.media, $"posts[{i}].media");
                Require(CuttableScrap.ValidPolygon(post.polygon), $"posts[{i}].polygon", "서로 다른 정점 3개 이상, 좌표 범위 0~1");
                if (post.comments != null)
                    for (int c = 0; c < post.comments.Length; c++)
                    {
                        var comment = post.comments[c];
                        string commentPath = $"posts[{i}].comments[{c}]";
                        Words(comment?.words, comment?.body, commentPath);
                        Require(comment.depth >= 0 && comment.depth <= 2, commentPath + ".depth", "댓글 깊이는 0~2 범위여야 합니다.");
                        if (!string.IsNullOrEmpty(comment.avatar)) Picture(comment.avatar, commentPath + ".avatar");
                        if (!string.IsNullOrEmpty(comment.media)) Picture(comment.media, commentPath + ".media");
                    }
                if (post.clues == null) continue;
                var anchors = new HashSet<(int row, int start)>();
                foreach (var clue in post.clues)
                {
                    string path = $"posts[{i}].clues";
                    Id(clue?.id, path);
                    Require(CuttableScrap.ValidPolygon(clue.polygon), path + "." + clue.id + ".polygon", "정점 좌표를 확인하세요.");
                    Require(clue.kind == ScrapKind.Image || clue.kind == ScrapKind.Text, path, "사진 또는 글자 유형을 지정하세요.");
                    path += "." + clue.id;
                    if (clue.kind == ScrapKind.Image)
                    {
                        Require(clue.anchor is ClueAnchor.Auto or ClueAnchor.Photo or ClueAnchor.CommentPhoto,
                            path + ".anchor", "사진 또는 댓글 사진 위치를 지정하세요.");
                        if (clue.anchor == ClueAnchor.CommentPhoto)
                        {
                            Require(clue.commentIndex >= 0 && clue.commentIndex < (post.comments?.Length ?? 0),
                                path + ".commentIndex", "댓글 번호를 확인하세요.");
                            var commentMedia = !string.IsNullOrEmpty(clue.media)
                                ? clue.media : post.comments[clue.commentIndex].media;
                            Picture(commentMedia, path + ".media");
                        }
                        else
                        {
                            Picture(clue.media, path + ".media");
                        }
                        continue;
                    }
                    if (clue.anchor == ClueAnchor.Auto)
                    {
                        Require(string.IsNullOrEmpty(clue.tokenText), path + ".anchor", "텍스트 위치를 본문 또는 댓글로 지정하세요.");
                        Require(!string.IsNullOrEmpty(clue.words) && hasArt("Words/" + clue.words), path, "글자 그림 누락");
                        continue;
                    }
                    Require(clue.anchor is ClueAnchor.Body or ClueAnchor.Comment, path + ".anchor", "본문 또는 댓글을 지정하세요.");
                    int row = -1;
                    if (clue.anchor == ClueAnchor.Comment)
                    {
                        row = clue.commentIndex;
                        Require(row >= 0 && row < (post.comments?.Length ?? 0), path + ".commentIndex", "댓글 번호를 확인하세요.");
                    }
                    scanner ??= new TextTokenScanner(stage.faces);
                    string source = row < 0 ? post.body : post.comments[row].body;
                    Require(scanner.TryFind(source, clue.tokenText, clue.occurrence, out var token), path + ".tokenText",
                        "카오모지, 해시태그 또는 이모지 하나를 통째로 지정하고 독립된 항목의 순번(0부터)을 확인하세요.");
                    Require(anchors.Add((row, token.Start)), path + ".occurrence", "이미 사용한 텍스트 위치입니다.");
                    Words(clue.words, clue.tokenText, path + ".words");
                }
            }
            for (int i = 0; i < stage.faces.Length; i++)
            {
                var face = stage.faces[i];
                string path = $"faces[{i}]";
                Id(face?.id, path);
                Words(face.words, face.body, path + ".words");
                Required(face.tone, path + ".tone");
            }

            void Candidates(string[] keys, string path, HashSet<string> seen)
            {
                Require(keys != null, path, "후보 배열을 지정하세요. 예시 [\"SMILE\"]");
                foreach (var key in keys)
                {
                    var face = stage.FindFace(key);
                    Require(face != null && !face.emoji && seen.Add(key), path,
                        $"{key} 후보를 확인하세요. 등록된 카오모지를 한 등급에 한 번만 지정하세요.");
                }
            }

            bool SlotsCompatible(ScrapKind[] slots, IEnumerable<ScrapKind> kinds)
            {
                if (slots == null || slots.Length == 0) return true;
                var list = kinds.ToArray();
                if (slots.Length != list.Length) return false;
                int slotImg = slots.Count(k => k == ScrapKind.Image);
                int slotTxt = slots.Count(k => k == ScrapKind.Text);
                int slotAny = slots.Count(k => k == ScrapKind.Any);
                int needImg = list.Count(k => k == ScrapKind.Image);
                int needTxt = list.Count(k => k == ScrapKind.Text);
                int overflow = Math.Max(0, needImg - slotImg) + Math.Max(0, needTxt - slotTxt);
                return overflow <= slotAny;
            }

            HashSet<string> CheckTrend(Trend trend, string path)
            {
                Require(trend != null, path, "정답 조합을 하나 지정하세요.");
                Required(trend.title, path + ".title");
                Require(trend.clueIds?.Length > 0, path + ".clueIds", "단서 게시물 ID를 하나 이상 지정하세요.");
                var clues = new HashSet<string>();
                for (int i = 0; i < trend.clueIds.Length; i++)
                {
                    var id = trend.clueIds[i];
                    Require(stage.FindPiece(id) != null && clues.Add(id), $"{path}.clueIds[{i}]",
                        $"등록된 게시물 ID를 중복 없이 지정하세요. 입력값 {id}");
                }
                if (!string.IsNullOrEmpty(trend.resultMedia)) Picture(trend.resultMedia, path + ".resultMedia");
                else Picture(trend.Result(stage), path + ".resultMedia");
                if (trend.slots?.Length > 0)
                    Require(SlotsCompatible(trend.slots, trend.clueIds.Select(id => stage.FindPiece(id).Kind)),
                        path + ".slots", "정답 단서와 칸의 유형 및 개수가 다릅니다.");
                if (trend.alternatives != null)
                {
                    for (int a = 0; a < trend.alternatives.Length; a++)
                    {
                        var alt = trend.alternatives[a];
                        string altPath = $"{path}.alternatives[{a}]";
                        Require(alt?.required?.Length == trend.clueIds.Length, altPath + ".required",
                            $"기본 조합과 동일한 단서 수({trend.clueIds.Length}개)가 필요합니다.");
                        var groupKinds = new ScrapKind[alt.required.Length];
                        for (int g = 0; g < alt.required.Length; g++)
                        {
                            var group = alt.required[g];
                            string groupPath = $"{altPath}.required[{g}].pieceIds";
                            Require(group?.pieceIds?.Length > 0, groupPath, "동치 단서 ID를 하나 이상 지정하세요.");
                            var seenPieces = new HashSet<string>();
                            ScrapKind firstKind = ScrapKind.Any;
                            for (int p = 0; p < group.pieceIds.Length; p++)
                            {
                                var pieceId = group.pieceIds[p];
                                var piece = stage.FindPiece(pieceId);
                                Require(piece != null && seenPieces.Add(pieceId), $"{groupPath}[{p}]",
                                    $"등록된 조각 ID를 중복 없이 지정하세요. 입력값 {pieceId}");
                                if (p == 0) firstKind = piece.Kind;
                                else if (trend.slots?.Length > 0 && piece.Kind != firstKind)
                                    firstKind = ScrapKind.Any;
                            }
                            groupKinds[g] = firstKind;
                        }
                        if (trend.slots?.Length > 0)
                        {
                            Require(SlotsCompatible(trend.slots, groupKinds) &&
                                alt.required.All(g => g.pieceIds.Select(id => stage.FindPiece(id).Kind).Distinct().Count() == 1 ||
                                    trend.slots.Contains(ScrapKind.Any)),
                                altPath + ".required", "대체 정답 조합이 칸의 유형 및 개수와 호환되지 않습니다.");
                        }
                    }
                }
                Words(trend.responseWords, trend.response, path + ".responseWords");
                Candidates(trend.accepted, path + ".accepted", new HashSet<string>());
                return clues;
            }

            var primary = CheckTrend(stage.trend, "trend");
            if (stage.HasConspiracy)
            {
                var alternate = CheckTrend(stage.conspiracy, "conspiracy");
                if (stage.trend.slots?.Length > 0)
                    Require(SlotsCompatible(stage.trend.slots, alternate.Select(id => stage.FindPiece(id).Kind)),
                        "conspiracy.slots", "특수 조합도 기본 칸에 들어가야 합니다.");
                Require(primary.Count == alternate.Count && !primary.SetEquals(alternate),
                    "conspiracy.clueIds", "기본 조합과 단서 수가 같고 구성이 달라야 합니다.");
            }
            if (stage.overrideSpecialRewards)
                Require(stage.specialRewards?.trendUpload != null && stage.specialRewards.conspiracyUpload != null &&
                    stage.specialRewards.wrongReply != null, "specialRewards", "특수 보상표를 완성하세요.");

            void ReactionFields(Reaction reaction, string path)
            {
                Required(reaction?.text, path + ".text");
                Required(reaction.desktopText, path + ".desktopText");
                if (!string.IsNullOrEmpty(reaction.media))
                    Picture(reaction.media, path + ".media");
            }

            for (int i = 0; i < count; i++)
            {
                var letter = stage.letters[i];
                string path = $"letters[{i}]";
                Id(letter?.id, path);
                MessageFields(letter, path, true);
                Require(letter.cropLeft >= 0, path + ".cropLeft", "왼쪽 여백은 0 이상이어야 합니다.");
                int n = letter.best?.Length ?? 0;
                Require(n >= 1, path + ".best",
                    "슈퍼 정답을 1개 이상 지정하세요.");
                var seen = new HashSet<string>();
                Candidates(letter.best, path + ".best", seen);
                Candidates(letter.good, path + ".good", seen);
                ReactionFields(letter.superReaction, path + ".superReaction");
                ReactionFields(letter.goodReaction, path + ".goodReaction");
                ReactionFields(letter.wrongReaction, path + ".wrongReaction");
            }
        }
    }
}
