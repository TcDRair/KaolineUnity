using System;
using System.Collections.Generic;
using System.Linq;
using Kaoline;

internal static class TextClueCandidates
{
    internal static Clue[] Extract(Post post, Face[] faces)
    {
        var scanner = new TextTokenScanner(faces);
        var index = StageCatalog.Read<WordIndex>("WordIndex").entries
            .Where(e => !string.IsNullOrEmpty(e.body)).ToLookup(e => TextTokenScanner.Key(e.body));
        var art = StageArtMigration.Library;
        var existing = post.clues ?? Array.Empty<Clue>();
        var ids = existing.Select(c => c.id).ToHashSet();
        var result = new List<Clue>();
        void Scan(string text, int row)
        {
            var seen = new Dictionary<(bool face, string key),int>();
            var anchor = row < 0 ? ClueAnchor.Body : ClueAnchor.Comment;
            foreach (var token in scanner.Scan(text))
            {
                if (token.Kind == TextTokenKind.Text) continue;
                var key = TextTokenScanner.Key(token.Text);
                var identity = (token.FaceId != null, token.FaceId ?? key);
                seen.TryGetValue(identity, out int occurrence);
                seen[identity] = occurrence + 1;
                if (existing.Any(c => c.anchor == anchor && (row < 0 || c.commentIndex == row) &&
                    c.occurrence == occurrence && (token.FaceId == null ? TextTokenScanner.Key(c.tokenText ?? "") == key :
                        scanner.FaceIdFor(TextTokenScanner.Key(c.tokenText ?? "")) == token.FaceId))) continue;
                var face = faces.FirstOrDefault(f => token.FaceId != null ? f.id == token.FaceId :
                    f.emoji && TextTokenScanner.Key(f.body ?? "") == key);
                var entry = index[key].Concat(token.FaceId != null && face != null ?
                    index[TextTokenScanner.Key(face.body)] : Array.Empty<WordEntry>()).OrderByDescending(e => e.key == face?.words)
                    .FirstOrDefault(e => StageArtMigration.Lookup(art ? art.entries : Array.Empty<StageAsset.MediaBinding>(), "Words", e.key));
                string stem = $"{post.id}-text-{row + 1}-{token.Start}";
                string id = stem;
                for (int suffix = 2; !ids.Add(id); suffix++) id = stem + "-" + suffix;
                result.Add(new Clue
                {
                    id = id, kind = ScrapKind.Text, anchor = anchor, commentIndex = Math.Max(0, row),
                    occurrence = occurrence, tokenText = entry?.body ?? token.Text, words = entry?.key
                });
            }
        }
        Scan(post.body, -1);
        for (int i = 0; i < (post.comments?.Length ?? 0); i++) Scan(post.comments[i].body, i);
        return result.ToArray();
    }

    internal static Clue[] RegisterAll(Post post, Face[] faces, out Clue[] missingArt)
    {
        var extracted = Extract(post, faces);
        var ready = extracted.Where(c => !string.IsNullOrEmpty(c.words)).ToArray();
        missingArt = extracted.Where(c => string.IsNullOrEmpty(c.words)).ToArray();
        if (ready.Length > 0)
            post.clues = (post.clues ?? Array.Empty<Clue>()).Concat(ready).ToArray();
        return ready;
    }

    internal static void Verify()
    {
        var stage = StageCatalog.Load().Default;
        var face = stage.FindFace("HAPPY");
        var post = new Post { id = "test", body = "(###) " + face.body + " #(해시태그) 🍓🍓",
            comments = new[] { new FeedComment { body = "🍓 #(해시태그)" } } };
        var clues = Extract(post, stage.faces);
        if (clues.Length != 6 || clues[0].words != face.words || clues[1].tokenText != "#(해시태그)" ||
            clues[2].words != "Emoji09_Berry" || clues[3].occurrence != 1 ||
            clues[4].occurrence != 0 || clues[4].anchor != ClueAnchor.Comment ||
            clues[5].tokenText != "#(해시태그)" || clues[5].anchor != ClueAnchor.Comment ||
            clues.Select(c => c.id).Distinct().Count() != clues.Length)
            throw new Exception("텍스트 조각 추출 오류");
        post.clues = clues;
        if (Extract(post, stage.faces).Length != 0) throw new Exception("텍스트 조각 중복");
    }
}
