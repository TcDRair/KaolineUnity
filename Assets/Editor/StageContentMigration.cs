using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class StageContentMigration
{
    internal const string Root = "Assets/StageContent";

    [MenuItem("Kaoline/Content/1. Preview Migration")]
    static void PreviewMenu() => Preview();
    [MenuItem("Kaoline/Content/2. Apply Migration")]
    static void ApplyMenu()
    {
        int count = Preview();
        if (count > 0 && EditorUtility.DisplayDialog("공용 콘텐츠 이전", $"{count}개 스테이지를 이전할까요?", "적용", "취소"))
            Apply();
    }

    public static int Preview() => Run(false);
    public static int Apply() => Run(true);

    internal static void ValidateReferences(StageAsset asset, bool persistent = true)
    {
        if (!asset.sharedContent)
            throw new FormatException($"{asset.name} 공용 콘텐츠 이전이 필요합니다.");
        foreach (var source in StageArtMigration.Sources(asset))
        {
            if (persistent && !EditorUtility.IsPersistent(source)) throw new FormatException($"{source.name} 저장되지 않은 참조");
            if (source is FaceLibrary) continue;
            using var serialized = new SerializedObject(source);
            var media = source is PostAsset post ? post.media : asset.media;
            foreach (var field in StageArtMigration.Fields(serialized).Where(f => StageArtMigration.IsMedia(f.name)))
                if (!string.IsNullOrEmpty(field.stringValue) &&
                    media.Count(b => b.key == field.stringValue && b.image) != 1)
                    throw new FormatException($"{source.name} {field.propertyPath} 그림 연결 누락 또는 중복: {field.stringValue}");
        }
    }

    static IEnumerable<T> Existing<T>() where T : ScriptableObject =>
        AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets" })
            .Select(id => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(id))).Where(item => item);

    static int Run(bool apply)
    {
        var stages = StageArtMigration.Stages.ToArray();
        var changes = new List<(StageAsset target, StageAsset before, StageAsset after)>();
        var created = new List<ScriptableObject>();
        var saved = new List<string>();
        var authors = Existing<Author>().ToList();
        FaceLibrary library = null;
        T New<T>(string name) where T : ScriptableObject
        {
            var item = ScriptableObject.CreateInstance<T>();
            item.name = name;
            created.Add(item);
            return item;
        }

        void Compare(StageAsset original, StageAsset converted)
        {
            var before = original.CreateDefinition();
            var after = converted.CreateDefinition();
            StageLibrary.Validate(converted);
            if (JsonUtility.ToJson(before) != JsonUtility.ToJson(after) ||
                original.media.Any(b => after.ResolveArt("Media/" + b.key) != b.image))
                throw new FormatException(original.name + " 이전 전후 데이터 또는 그림 불일치");
        }

        try
        {
            foreach (var target in stages)
            {
                StageLibrary.Validate(target);
                if (target.sharedContent) continue;
                if (target.posts.Count > 0 || target.symbols || target.player || target.disabledFaces.Count > 0 ||
                    target.stage.letters.Any(l => l.writer) || target.stage.posts.Any(p => p.writer))
                    throw new FormatException(target.name + " 일부 공용 참조가 이미 존재합니다.");
                var asset = Object.Instantiate(target);
                asset.name = target.name;
                changes.Add((target, Object.Instantiate(target), asset));
                var data = asset.stage;
                Author Writer(string account, string key)
                {
                    var image = StageArtMigration.Lookup(asset.media, "Media", key);
                    var found = authors.SingleOrDefault(a => a.account == account && a.Key == key);
                    if (found)
                    {
                        if (found.avatar != image) throw new FormatException(account + " 아바타 불일치");
                        return found;
                    }
                    var author = New<Author>("Author_" + key);
                    author.account = account;
                    author.avatarKey = key;
                    author.avatar = image;
                    authors.Add(author);
                    return author;
                }
                void Assign(Message message)
                {
                    message.writer = Writer(message.author, message.avatar);
                    message.author = message.avatar = "";
                }
                asset.player = Writer(data.account, data.avatar);
                data.account = data.avatar = "";
                foreach (var letter in data.letters) Assign(letter);
                foreach (var row in data.posts)
                {
                    Assign(row);
                    var post = New<PostAsset>(target.name + "_" + row.id);
                    post.post = row;
                    var keys = (row.clues ?? Array.Empty<Clue>()).Select(c => c.media).Append(row.media);
                    post.media = asset.media.Where(b => keys.Contains(b.key)).ToArray();
                    asset.posts.Add(post);
                }
                if (!library) library = Existing<FaceLibrary>().SingleOrDefault();
                if (!library)
                {
                    library = New<FaceLibrary>("Faces");
                    library.faces = data.faces;
                }
                asset.symbols = library;
                asset.disabledFaces = library.faces.Select(f => f.id).Except(data.faces.Select(f => f.id)).ToList();
                data.posts = Array.Empty<Post>();
                data.faces = Array.Empty<Face>();
                asset.sharedContent = true;
                using var serialized = new SerializedObject(asset);
                var remaining = StageArtMigration.Fields(serialized).Where(f => StageArtMigration.IsMedia(f.name))
                    .Select(f => f.stringValue).ToHashSet();
                var moved = asset.posts.SelectMany(p => p.media).Select(b => b.key)
                    .Concat(asset.posts.Select(p => p.post.writer.Key)).Concat(data.letters.Select(l => l.writer.Key))
                    .Append(asset.player.Key).ToHashSet();
                asset.media = asset.media.Where(b => remaining.Contains(b.key) || !moved.Contains(b.key)).ToArray();
                Compare(target, asset);
            }
            Debug.Log($"공용 콘텐츠 {(apply ? "적용 대상" : "미리보기")} {changes.Count}개 스테이지, 새 에셋 {created.Count}개\n" +
                string.Join("\n", created.Select(item => item.name)));
            if (!apply || changes.Count == 0) return changes.Count;
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "StageContent");
            foreach (var item in created.OrderBy(item => item is PostAsset))
            {
                string safe = string.Concat(item.name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
                var path = AssetDatabase.GenerateUniqueAssetPath($"{Root}/{safe}.asset");
                if (File.Exists(path)) throw new IOException(path);
                AssetDatabase.CreateAsset(item, path);
                if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(path) != item) throw new IOException(path);
                saved.Add(path);
            }
            foreach (var change in changes)
            {
                EditorUtility.CopySerialized(change.after, change.target);
                EditorUtility.SetDirty(change.target);
                AssetDatabase.SaveAssetIfDirty(change.target);
                Compare(change.before, change.target);
            }
            return changes.Count;
        }
        catch
        {
            if (saved.Count > 0)
            {
                foreach (var change in changes)
                {
                    change.before.name = change.target.name;
                    EditorUtility.CopySerialized(change.before, change.target);
                    EditorUtility.SetDirty(change.target);
                    AssetDatabase.SaveAssetIfDirty(change.target);
                }
                foreach (var path in saved.AsEnumerable().Reverse()) AssetDatabase.DeleteAsset(path);
            }
            throw;
        }
        finally
        {
            foreach (var change in changes)
            {
                Object.DestroyImmediate(change.before);
                Object.DestroyImmediate(change.after);
            }
            foreach (var item in created.Where(item => item && !EditorUtility.IsPersistent(item)))
                Object.DestroyImmediate(item);
        }
    }
}
