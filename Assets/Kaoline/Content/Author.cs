using System;
using UnityEngine;

namespace Kaoline
{
    [CreateAssetMenu(menuName = "Kaoline/Author")]
    public sealed class Author : ScriptableObject
    {
        public string account;
        public Texture2D avatar;
        [HideInInspector] public string avatarKey;
        public string Key => string.IsNullOrEmpty(avatarKey) ? "author_" + account : avatarKey;

        internal void Bind(StageDefinition copy)
        {
            if (string.IsNullOrWhiteSpace(account) || !avatar)
                throw new FormatException($"[{copy.id}] 작성자 {name}의 계정과 아바타를 확인하세요.");
            copy.BindMedia(Key, avatar);
        }
    }
}
