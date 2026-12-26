using System;

namespace Kaoline
{
    [Serializable]
    public sealed class StageDefinition
    {
        public string id, title, version, theme, account, avatar, uploadTime, rules;
        public int order, day, commentCount;
        public string DayLabel => day == 1 ? "첫날" : day + "일 차";
        public Rewards rewards;
        public Post[] posts;
        public Letter[] letters;
        public Trend trend;
        public Face[] faces;

        public const int UploadLimit = 30;
        public static StageDefinition Load() => StageCatalog.Load().Default;
        public Post FindPost(string key) => Array.Find(posts, post => post.id == key);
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
    public sealed class Delta
    {
        public int followers, suspicion;
    }

    [Serializable]
    public class Message
    {
        public string id, time, author, avatar, link, body, words, media;
    }

    [Serializable]
    public sealed class Post : Message
    {
        public bool reply;
        public int likes;
    }

    [Serializable]
    public sealed class Letter : Message
    {
        public int cropLeft;
        public string[] best, good;
        public Reaction superReaction, goodReaction, wrongReaction;
    }

    [Serializable]
    public sealed class Reaction
    {
        public string text, desktopText, media;
    }

    [Serializable]
    public sealed class Trend
    {
        public string title, response, responseWords;
        // The first clue supplies the image, independent of the player's selection order.
        public string[] clueIds;
        public string[] accepted;
    }

    [Serializable]
    public sealed class Face
    {
        public string id, body, words, tone;
        public bool emoji;
    }
}
