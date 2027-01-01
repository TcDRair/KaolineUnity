using System;

namespace Kaoline
{
    [Serializable]
    public sealed class StageDefinition
    {
        [NonSerialized] internal System.Collections.Generic.Dictionary<string, UnityEngine.Texture2D> artwork;
        internal void BindMedia(string key, UnityEngine.Texture2D image)
        {
            var path = "Media/" + key;
            if (string.IsNullOrWhiteSpace(key) || !image ||
                (artwork.TryGetValue(path, out var previous) && previous != image))
                throw new FormatException($"[{id}] 그림 참조 누락 또는 충돌: {key}");
            artwork[path] = image;
        }
        public UnityEngine.Texture2D ResolveArt(string path)
        {
            if (DebugSettings.PixelFontKaomoji && path != null && path.StartsWith("Words/"))
            {
                var pixel = UnityEngine.Resources.Load<UnityEngine.Texture2D>("Kaoline/WordsPixel/" + path.Substring("Words/".Length));
                if (pixel != null) return pixel;
            }
            return artwork != null && artwork.TryGetValue(path, out var image)
                ? image : UnityEngine.Resources.Load<UnityEngine.Texture2D>("Kaoline/" + path);
        }
        public string id, title, version, theme, account, avatar, uploadTime, rules;
        public int order, day, commentCount;
        public string DayLabel => day == 1 ? "첫날" : day + "일 차";
        public Rewards rewards;
        public Post[] posts;
        public Letter[] letters;
        public Trend trend, conspiracy;
        // Unity serializes optional inline classes as empty objects in .asset files.
        public bool HasConspiracy => conspiracy != null &&
            (!string.IsNullOrEmpty(conspiracy.title) || conspiracy.clueIds?.Length > 0 ||
             conspiracy.alternatives?.Length > 0 ||
             !string.IsNullOrEmpty(conspiracy.response) || !string.IsNullOrEmpty(conspiracy.responseWords) ||
             conspiracy.accepted?.Length > 0);
        public bool overrideSpecialRewards;
        public SpecialRewards specialRewards;
        [NonSerialized] private SpecialRewards defaults;
        internal SpecialRewards Special => overrideSpecialRewards ? specialRewards : defaults ??= new SpecialRewards();
        public Face[] faces;

        public const int UploadLimit = 30;
        public static StageDefinition Load() => StageCatalog.Load().Default;
        public Post FindPost(string key) => Array.Find(posts, post => post.id == key);
        public ScrapPiece FindPiece(string id, bool legacy = false)
        {
            foreach (var post in posts)
            {
                if (post == null || string.IsNullOrEmpty(id)) continue;
                if (legacy && post.id == id)
                    return post.clues?.Length > 1 ? null : post.Piece(0);
                if (legacy) continue;
                for (int i = 0; i < post.PieceCount; i++)
                {
                    var piece = post.Piece(i);
                    if (piece.id == id) return piece;
                }
            }
            return null;
        }

        public Face FindFace(string key) => Array.Find(faces, face => face.id == key);
        public Letter FindLetter(string key) => Array.Find(letters, letter => letter.id == key);
    }

    [Serializable]
    public sealed class Rewards
    {
        public Delta upload, superReply, goodReply, wrongReply;
        public int bonus;
    }

    [Serializable]
    public sealed class SpecialRewards
    {
        public Delta trendUpload = new() { followers = 40, suspicion = -20 };
        public Delta conspiracyUpload = new() { followers = 100, suspicion = 20 };
        public Delta wrongReply = new() { followers = 17, suspicion = 10 };
        public int bonus = 20;
    }

    [Serializable]
    public sealed class Delta
    {
        public int followers, suspicion;
    }

    [Serializable]
    public class Message
    {
        public Author writer;
        public string id, time, author, avatar, link, body, words, media;
        public string[] reveals;

        internal void ResolveAuthor(StageDefinition copy, Author source)
        {
            if (!source) throw new FormatException($"[{copy.id}] {id} 작성자 누락");
            source.Bind(copy);
            author = source.account;
            avatar = source.Key;
            writer = null;
        }
    }

    [Serializable]
    public sealed class Post : Message
    {
        public float[] polygon;
        [NonSerialized] public CuttableScrap cut;
        public bool reply;
        [UnityEngine.Tooltip("인용할 댓글 번호(0부터). -1이면 연결한 게시물 본문을 인용합니다.")]
        public int quoteCommentIndex = -1;
        public int likes;
        public int displayCommentCount;
        public bool crowdedComments;
        public Clue[] clues;
        public FeedComment[] comments;
        public int PieceCount => clues?.Length > 0 ? clues.Length : 1;
        public ScrapPiece Piece(int index) => new(this, clues?.Length > 0 ? clues[index] : null);
    }

    [Serializable]
    public sealed class FeedComment
    {
        public string body, words;
        public int depth;
        public bool sameAsAuthor;
        public Author writer;
        public string author, avatar;
        public string media;
    }

    public enum ScrapKind { Any, Image, Text }
    public enum ClueAnchor { Auto, Photo, Body, Comment, CommentPhoto }

    [Serializable]
    public sealed class Clue
    {
        public string id, media, words;
        public ScrapKind kind;
        public ClueAnchor anchor;
        public int commentIndex, occurrence;
        public string tokenText;
        public float[] polygon;
        [NonSerialized] public CuttableScrap cut;
    }

    public sealed class ScrapPiece
    {
        public readonly Post post;
        public readonly Clue clue;
        internal ScrapPiece(Post post, Clue clue) { this.post = post; this.clue = clue; }
        public string id => clue?.id ?? post.id;
        public ScrapKind Kind => clue?.kind ?? (post.cut?.usePhoto == true ? ScrapKind.Image : ScrapKind.Text);
        public string media => !string.IsNullOrEmpty(clue?.media) ? clue.media
            : clue?.anchor == ClueAnchor.CommentPhoto && post.comments != null &&
              clue.commentIndex >= 0 && clue.commentIndex < post.comments.Length
                ? post.comments[clue.commentIndex].media : post.media;
        public string words => clue?.words ?? post.words;
        public float[] Polygon => clue?.polygon ?? post.polygon;
        public CuttableScrap cut => clue?.cut ?? post.cut;
        public static implicit operator ScrapPiece(Post post) => post?.Piece(0);
    }

    [Serializable]
    public sealed class Letter : Message
    {
        public const string PlayerToken = "{player}";
        public int cropLeft;
        public bool showQuote;
        public string[] best, good;
        public Reaction superReaction, goodReaction, wrongReaction;
    }

    [Serializable]
    public sealed class Reaction
    {
        public string text, desktopText, media;
    }

    [Serializable]
    public sealed class ClueGroup
    {
        public string[] pieceIds;
    }

    [Serializable]
    public sealed class ClueCombination
    {
        public ClueGroup[] required;
    }

    [Serializable]
    public sealed class Trend
    {
        public string title, response, responseWords;
        public string resultMedia;
        public ScrapKind[] slots;
        public string Result(StageDefinition stage)
        {
            if (!string.IsNullOrEmpty(resultMedia)) return resultMedia;
            var first = clueIds?.Length > 0 ? clueIds[0] : alternatives?[0]?.required?[0]?.pieceIds?[0];
            return stage.FindPiece(first)?.media;
        }
        public string[] clueIds;
        public ClueCombination[] alternatives;
        public string[] accepted;
        internal bool GrantsBonus(Face face) => !face.emoji && Array.IndexOf(accepted, face.id) >= 0;
    }

    public enum FaceTab { Smile, Sad, Sparkle }

    [Serializable]
    public sealed class Face
    {
        public string id, body, words, tone;
        public bool emoji, locked;
        public FaceTab tab;
        [UnityEngine.Tooltip("표시 순서 (1부터). 이모지의 0은 이전 저장 전용입니다.")]
        public int sortOrder;
        internal Face Copy() => (Face)MemberwiseClone();
    }
}
