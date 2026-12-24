using System;
using UnityEngine;

namespace Kaoline
{
    [Serializable]
    public sealed class PuddingStage
    {
        public Post[] posts;
        public Letter letter;
        public Trend trend;
        public Face[] faces;

        public static PuddingStage Load()
        {
            var asset = Resources.Load<TextAsset>("Kaoline/PuddingDay");
            return JsonUtility.FromJson<PuddingStage>(asset.text);
        }

        public Post FindPost(string id) => Array.Find(posts, post => post.id == id);
        public Face FindFace(string id) => Array.Find(faces, face => face.id == id);
    }

    [Serializable]
    public sealed class Post
    {
        public string id;
        public string time;
        public string author;
        public string link;
        public bool reply;
        public string body;
        public string media;
        public int likes;
    }

    [Serializable]
    public sealed class Letter
    {
        public string id;
        public string author;
        public string link;
        public string body;
        public string media;
        public string best;
        public string[] good;
    }

    [Serializable]
    public sealed class Trend
    {
        public string title;
        public string basePost;
        public string attachedPost;
        public string[] accepted;
        public string response;
        public string wrongPost;
        public string wrongResponse;
    }

    [Serializable]
    public sealed class Face
    {
        public string id;
        public string body;
        public string tone;
    }
}
