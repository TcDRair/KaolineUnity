using System;
using UnityEngine;

namespace Kaoline
{
    [Serializable]
    public sealed class PuddingStage
    {
        public string id, title, version, theme, account, uploadTime, rules;
        public int order, day;
        public Rewards rewards;
        public Post[] posts;
        public Letter[] letters;
        public Trend trend;
        public Face[] faces;

        public bool IsPilot => rules == "pilot-v1";
        public int UploadLimit => IsPilot ? 30 : 1;
        public static PuddingStage Load() => StageCatalog.Load().Default;
        public Post FindPost(string key) => Array.Find(posts, post => post.id == key);
        public Face FindFace(string key) => Array.Find(faces, face => face.id == key);
        public Letter FindLetter(string key) => Array.Find(letters, letter => letter.id == key);
    }

    [Serializable]
    public sealed class Rewards
    {
        public Delta upload, miss, superReply, goodReply, wrongReply;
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
        public string id, time, author, link, body, words, media;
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
        public string[] best, good;
        public Reaction superReaction, goodReaction, wrongReaction;
    }

    [Serializable]
    public sealed class Reaction
    {
        public string text, media;
    }

    [Serializable]
    public sealed class Trend
    {
        public string title, basePost, attachedPost, response, responseWords;
        public string wrongPost, wrongResponse, wrongWords;
        public string[] accepted;
    }

    [Serializable]
    public sealed class Face
    {
        public string id, body, words, tone;
        public bool emoji;
    }
}
