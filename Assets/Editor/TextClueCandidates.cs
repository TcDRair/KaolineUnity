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
            var seen = new Dictionary<string,int>();
            var anchor = row < 0 ? ClueAnchor.Body : ClueAnchor.Comment;
            foreach (var token in scanner.Scan(text))
            {
                if (token.Kind == TextTokenKind.Text) continue;
                var key = TextTokenScanner.Key(token.Text);
                seen.TryGetValue(key, out int occurrence);
                seen[key] = occurrence + 1;
                if (existing.Any(c => c.anchor == anchor && (row < 0 || c.commentIndex == row) &&
                    c.occurrence == occurrence && TextTokenScanner.Key(c.tokenText ?? "") == key)) continue;
                var face = faces.FirstOrDefault(f => token.FaceId != null ? f.id == token.FaceId :
                    f.emoji && TextTokenScanner.Key(f.body ?? "") == key);
                var entry = index[key].OrderByDescending(e => e.key == face?.words)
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

    internal static void Verify()
    {
        var stage = StageCatalog.Load().Default;
        var face = stage.FindFace("HAPPY");
        var post = new Post { id = "test", body = face.body + " 🍓🍓",
            comments = new[] { new FeedComment { body = "🍓" } } };
        var clues = Extract(post, stage.faces);
        if (clues.Length != 4 || clues[0].words != face.words || clues[1].words != "Emoji09_Berry" ||
            clues[2].occurrence != 1 || clues[3].occurrence != 0 || clues[3].anchor != ClueAnchor.Comment ||
            clues.Select(c => c.id).Distinct().Count() != clues.Length)
            throw new Exception("텍스트 조각 추출 오류");
        post.clues = clues;
        if (Extract(post, stage.faces).Length != 0) throw new Exception("텍스트 조각 중복");
    }
}
