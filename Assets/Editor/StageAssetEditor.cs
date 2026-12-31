using System;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;

public abstract class ContentEditor : Editor
{
    protected StageAsset Asset => target as StageAsset;
    const float PreviewHeight = 80;
    bool dark;
    StageAsset.MediaBinding[] Media => target is PostAsset post ? post.media : Asset.media;

    protected void Fields(SerializedProperty parent, params string[] names)
    {
        foreach (var name in names)
        {
            var field = parent.FindPropertyRelative(name);
            Draw(field);
        }
    }

    protected void Draw(SerializedProperty field)
    {
        if (field.name is "author" or "avatar") return;
        if (field.name == "writer")
        {
            EditorGUILayout.PropertyField(field, new GUIContent("작성자"));
            return;
        }
        if (field.name == "polygon") return; // Sample fallback, overridden by the model outline.
        if (field.propertyType == SerializedPropertyType.String && StageArtMigration.IsWord(field.name))
        {
            var library = StageArtMigration.Library;
            var picture = library ? StageArtMigration.Lookup(library.entries, "Words", field.stringValue) : null;
            if (picture) ArtPreview.Draw(picture, PreviewHeight, dark);
            using var line = new EditorGUILayout.HorizontalScope();
            GUILayout.Label(picture ? "문장 그림" : "문장 그림 미등록");
            if (picture && GUILayout.Button(dark ? "흰 배경" : "검정 배경", GUILayout.Width(72))) dark = !dark;
            if (GUILayout.Button("찾기 · 적용", GUILayout.Width(88)))
            {
                var path = field.propertyPath;
                serializedObject.ApplyModifiedProperties();
                var owner = Asset ? Asset : StudioPreview.Selected;
                if (!owner || !StageArtMigration.Sources(owner).Contains(target))
                    owner = StageArtMigration.Stages.FirstOrDefault(a => StageArtMigration.Sources(a).Contains(target));
                if (owner) WordArtEditor.Open(owner, target, path);
                else EditorUtility.DisplayDialog("문장 그림", "스테이지에 먼저 연결하세요.", "확인");
                GUIUtility.ExitGUI();
            }
            return;
        }
        if (field.propertyType == SerializedPropertyType.String && StageArtMigration.IsMedia(field.name))
        {
            var current = StageArtMigration.Lookup(Media, "Media", field.stringValue);
            EditorGUI.BeginChangeCheck();
            var image = (Texture2D)EditorGUILayout.ObjectField(field.displayName, current, typeof(Texture2D), false);
            if (!EditorGUI.EndChangeCheck()) return;
            if (!image) { field.stringValue = ""; return; }
            var key = Media.FirstOrDefault(binding => binding.image == image).key;
            if (string.IsNullOrEmpty(key))
            {
                key = image.name;
                int suffix = 1;
                while (Media.Any(b => b.key == key) ||
                       (Resources.Load<Texture2D>("Kaoline/Media/" + key) is Texture2D old && old != image))
                    key = image.name + "_" + suffix++;
                var list = serializedObject.FindProperty("media");
                list.arraySize++;
                var binding = list.GetArrayElementAtIndex(list.arraySize - 1);
                binding.FindPropertyRelative("key").stringValue = key;
                binding.FindPropertyRelative("image").objectReferenceValue = image;
            }
            field.stringValue = key;
            return;
        }
        if (field.propertyType != SerializedPropertyType.Generic ||
            (field.isArray && field.name != "clueIds" && field.arrayElementType is "float" or "string" or "int"))
        {
            EditorGUILayout.PropertyField(field, true);
            return;
        }
        field.isExpanded = EditorGUILayout.Foldout(field.isExpanded, field.displayName, true);
        if (!field.isExpanded) return;
        using var indent = new EditorGUI.IndentLevelScope();
        if (field.isArray)
        {
            var size = Mathf.Max(0, EditorGUILayout.DelayedIntField("개수", field.arraySize));
            if (field.arraySize != size) field.arraySize = size;
            if (field.name == "clueIds") Answers(field);
            else for (int i = 0; i < size; i++) Draw(field.GetArrayElementAtIndex(i));
            return;
        }
        var child = field.Copy();
        var end = field.GetEndProperty();
        if (child.NextVisible(true) && !SerializedProperty.EqualContents(child, end))
            do { Draw(child.Copy()); }
            while (child.NextVisible(false) && !SerializedProperty.EqualContents(child, end));
    }

    void Answers(SerializedProperty answers)
    {
        var ids = Asset.Feed.Where(p => p != null).SelectMany(p =>
            Enumerable.Range(0,p.PieceCount).Select(i => p.Piece(i).id)).Where(id => !string.IsNullOrEmpty(id)).ToArray();
        for (int i = 0; i < answers.arraySize; i++)
        {
            var value = answers.GetArrayElementAtIndex(i);
            var options = ids.Contains(value.stringValue) ? ids : new[] { value.stringValue }.Concat(ids).ToArray();
            int selected = EditorGUILayout.Popup($"정답 {i + 1}",Array.IndexOf(options,value.stringValue),options);
            if (selected >= 0) value.stringValue = options[selected];
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("이 에셋을 사용하는 모든 스테이지에 변경이 반영됩니다.", MessageType.Info);
        Draw(serializedObject.FindProperty(target is PostAsset ? "post" : "faces"));
        if (serializedObject.ApplyModifiedProperties()) StudioPreview.Queue();
    }
}

[CustomEditor(typeof(PostAsset))]
public sealed class PostAssetEditor : ContentEditor
{
    private Clue[] candidates;
    private bool[] selected;
    private string snapshot;
    private string batchStatus;

    private static Face[] FacesFor(PostAsset asset)
    {
        var owner = StageArtMigration.Stages.FirstOrDefault(s => s.sharedContent && s.posts.Contains(asset));
        var library = owner ? owner.symbols : AssetDatabase.LoadAssetAtPath<FaceLibrary>("Assets/StageContent/Faces.asset");
        return library ? library.faces.Where(f => !owner || !owner.disabledFaces.Contains(f.id)).ToArray()
            : Array.Empty<Face>();
    }

    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();
        var asset = (PostAsset)target;
        var post = asset.post;
        if (candidates != null && snapshot != JsonUtility.ToJson(post)) candidates = null;
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("본문·댓글에서 텍스트 조각 후보 추출"))
            {
                candidates = TextClueCandidates.Extract(post, FacesFor(asset));
                selected = new bool[candidates.Length];
                snapshot = JsonUtility.ToJson(post);
                batchStatus = null;
            }
            if (GUILayout.Button("본문·댓글의 모든 텍스트 객체 일괄 등록"))
            {
                Undo.RecordObject(asset, "모든 텍스트 객체 일괄 등록");
                var added = TextClueCandidates.RegisterAll(post, FacesFor(asset), out var missing);
                if (added.Length > 0)
                {
                    EditorUtility.SetDirty(asset);
                    StudioPreview.Queue();
                }
                candidates = null;
                batchStatus = added.Length == 0 && missing.Length == 0
                    ? "이미 모든 텍스트 객체가 등록되어 있습니다."
                    : $"{added.Length}개 등록 완료" + (missing.Length > 0
                        ? $" · 문장 그림 미등록 {missing.Length}개 ({string.Join(", ", missing.Select(m => m.tokenText).Distinct())})"
                        : "");
            }
        }
        if (!string.IsNullOrEmpty(batchStatus)) EditorGUILayout.HelpBox(batchStatus, MessageType.Info);
        if (candidates == null) return;
        if (candidates.Length == 0) EditorGUILayout.HelpBox("추가할 텍스트 조각이 없습니다.", MessageType.Info);
        for (int i = 0; i < candidates.Length; i++)
        {
            var clue = candidates[i];
            string row = clue.anchor == ClueAnchor.Body ? "본문" : $"댓글 {clue.commentIndex + 1}";
            using var scope = new EditorGUI.DisabledScope(string.IsNullOrEmpty(clue.words));
            selected[i] = EditorGUILayout.ToggleLeft($"{row} · {clue.tokenText} · {clue.occurrence + 1}번째 · {clue.words ?? "문장 그림 미등록"}", selected[i]);
        }
        using (new EditorGUI.DisabledScope(!selected.Any(value => value)))
        {
            if (!GUILayout.Button("선택한 텍스트 조각 등록")) return;
            Undo.RecordObject(asset, "텍스트 조각 등록");
            post.clues = (post.clues ?? Array.Empty<Clue>()).Concat(candidates.Where((_, i) => selected[i])).ToArray();
            EditorUtility.SetDirty(asset);
            candidates = null;
            StudioPreview.Queue();
        }
    }
}

[CustomEditor(typeof(FaceLibrary))]
public sealed class FaceLibraryEditor : ContentEditor { }

[CustomEditor(typeof(Author))]
public sealed class AuthorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("이 작성자의 게시물과 답장, 플레이어 프로필에 함께 반영됩니다.", MessageType.Info);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("account"), new GUIContent("계정"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("avatar"), new GUIContent("아바타"));
        if (serializedObject.ApplyModifiedProperties()) StudioPreview.Queue();
    }
}

[CustomEditor(typeof(StageAsset))]
public sealed class StageAssetEditor : ContentEditor
{
    int tab;
    string previewView = "Day";
    string error;
    readonly string[] tabs = { "기본", "피드", "정답", "밤 답장", "기호", "그림" };

    void Symbols()
    {
        var library = Asset.symbols;
        if (!library) { EditorGUILayout.HelpBox("기본에서 공용 기호 목록을 지정하세요.", MessageType.Warning); return; }
        var disabled = serializedObject.FindProperty("disabledFaces");
        EditorGUILayout.HelpBox("체크한 기호만 등장합니다. 잠긴 기호는 발견 후 사용할 수 있습니다.", MessageType.Info);
        var stage = Asset.stage;
        var required = (stage.letters ?? Array.Empty<Letter>()).SelectMany(letter =>
            (letter.best ?? Array.Empty<string>()).Concat(letter.good ?? Array.Empty<string>()))
            .Concat(stage.trend?.accepted ?? Array.Empty<string>())
            .Concat(stage.conspiracy?.accepted ?? Array.Empty<string>()).ToHashSet();
        int options = library.faces.Count(f => !f.emoji && !f.locked && !Asset.disabledFaces.Contains(f.id));
        foreach (bool emoji in new[] { false, true })
        {
            EditorGUILayout.LabelField(emoji ? "이모지" : "카오모지", EditorStyles.boldLabel);
            foreach (var face in library.faces.Where(f => f.emoji == emoji && (!emoji || f.sortOrder > 0))
                .OrderBy(f => f.sortOrder))
            {
                var index = Asset.disabledFaces.IndexOf(face.id);
                string reason = required.Contains(face.id) ? "정답·답장에 사용 중" :
                    !face.emoji && !face.locked && options == 1 ? "기본 답장 1개 필요" : null;
                bool pinned = index < 0 && reason != null;
                using var locked = new EditorGUI.DisabledScope(pinned);
                var label = $"{face.body}  {face.tone}  ({face.id})" + (pinned ? " · " + reason : "");
                bool enabled = EditorGUILayout.ToggleLeft(new GUIContent(label,label),index < 0);
                if (enabled && index >= 0) disabled.DeleteArrayElementAtIndex(index);
                if (!enabled && index < 0)
                {
                    disabled.arraySize++;
                    disabled.GetArrayElementAtIndex(disabled.arraySize - 1).stringValue = face.id;
                }
            }
        }
        for (int i = Asset.disabledFaces.Count - 1; i >= 0; i--)
            if (!library.faces.Any(f => f.id == Asset.disabledFaces[i]) &&
                GUILayout.Button("삭제된 기호 설정 제거 · " + Asset.disabledFaces[i]))
                disabled.DeleteArrayElementAtIndex(i);
    }

    void Posts()
    {
        EditorGUILayout.PropertyField(serializedObject.FindProperty("posts"), new GUIContent("공용 게시물"), true);
        if (GUILayout.Button("새 게시물 추가"))
        {
            serializedObject.ApplyModifiedProperties();
            StageLibrary.AddPost(Asset);
            GUIUtility.ExitGUI();
        }
        if (Asset.stage.day >= 3 && GUILayout.Button("모든 게시물 텍스트 객체 일괄 등록"))
        {
            var library = Asset.symbols;
            var faces = library ? library.faces.Where(f => !Asset.disabledFaces.Contains(f.id)).ToArray() : Array.Empty<Face>();
            int totalAdded = 0, totalMissing = 0;
            foreach (var item in Asset.posts.Where(p => p).Distinct())
            {
                Undo.RecordObject(item, "모든 텍스트 객체 일괄 등록");
                var added = TextClueCandidates.RegisterAll(item.post, faces, out var missing);
                totalAdded += added.Length;
                totalMissing += missing.Length;
                if (added.Length > 0) EditorUtility.SetDirty(item);
            }
            if (totalAdded > 0) StudioPreview.Queue();
            Debug.Log($"[{Asset.stage.id}] 텍스트 객체 일괄 등록: {totalAdded}개 추가, 문장 그림 미등록 {totalMissing}개");
        }
        for (int i = 0; i < Asset.posts.Count; i++)
        {
            var post = Asset.posts[i];
            if (!post) continue;
            using var line = new EditorGUILayout.HorizontalScope();
            if (GUILayout.Button("편집 · " + post.name)) Selection.activeObject = post;
            if (GUILayout.Button("개별 복사본으로 교체"))
            {
                serializedObject.ApplyModifiedProperties();
                StageLibrary.AddPost(Asset, i);
                GUIUtility.ExitGUI();
            }
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        if (!Asset.sharedContent)
        {
            EditorGUILayout.HelpBox("Kaoline > Content에서 공용 콘텐츠 이전을 실행하세요.", MessageType.Warning);
            return;
        }
        var stage = serializedObject.FindProperty("stage");
        bool registered = StageLibrary.IsRegistered(Asset);
        EditorGUILayout.LabelField(registered ? "캠페인에 등록됨" : "초안 · 빌드 제외", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("설정", EditorStyles.boldLabel);
        tab = EditorGUILayout.Popup("편집 항목", tab, tabs);
        switch (tab)
        {
            case 0:
                if (registered) EditorGUILayout.HelpBox("기존 저장이 날짜와 ID를 참조합니다. 새 날짜는 복제해서 편집하세요.",MessageType.Info);
                using (new EditorGUI.DisabledScope(registered))
                {
                    Fields(stage,"id");
                    EditorGUI.BeginChangeCheck();
                    Fields(stage,"day");
                    if (EditorGUI.EndChangeCheck())
                        stage.FindPropertyRelative("order").intValue = stage.FindPropertyRelative("day").intValue;
                }
                Fields(stage,"title");
                EditorGUILayout.PropertyField(serializedObject.FindProperty("player"), new GUIContent("플레이어"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("symbols"), new GUIContent("공용 기호 목록"));
                var theme = stage.FindPropertyRelative("theme");
                var layouts = SnsLayout.Choices;
                int selected = EditorGUILayout.Popup("화면 배치",Array.IndexOf(layouts,theme.stringValue),layouts);
                if (selected >= 0) theme.stringValue = layouts[selected];
                break;
            case 1: Posts(); break;
            case 2:
                Fields(stage,"trend","conspiracy","rewards","overrideSpecialRewards","specialRewards");
                break;
            case 3: Fields(stage,"commentCount","letters"); break;
            case 4:
                Symbols();
                break;
            case 5:
                EditorGUILayout.HelpBox("사진은 게시물과 밤 답장, 아바타는 작성자, 결과 그림은 정답에서 지정합니다.",MessageType.Info);
                var cuts = serializedObject.FindProperty("cuts");
                for (int i = 0; i < cuts.arraySize; i++)
                {
                    var cut = cuts.GetArrayElementAtIndex(i);
                    var label = cut.FindPropertyRelative("postId").stringValue;
                    cut.isExpanded = EditorGUILayout.Foldout(cut.isExpanded, "절취선 그림 · " + label, true);
                    if (!cut.isExpanded) continue;
                    var model = cut.FindPropertyRelative("model");
                    var hole = cut.FindPropertyRelative("hole");
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(model, new GUIContent("외곽선 원본 (-model)"));
                    bool modelChanged = EditorGUI.EndChangeCheck();
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(hole, new GUIContent("빈자리"));
                    EditorGUILayout.PropertyField(cut.FindPropertyRelative("piece"), new GUIContent("조각"));
                    bool changed = EditorGUI.EndChangeCheck() || modelChanged;
                    if (modelChanged && !model.objectReferenceValue)
                        cut.FindPropertyRelative("path").ClearArray();
                    if (model.objectReferenceValue is Texture2D image)
                    {
                        var path = cut.FindPropertyRelative("path");
                        if (GUILayout.Button("외곽선 갱신") || changed)
                        {
                            try
                            {
                                var points = SpriteOutlineExtractor.Extract(image, hole.objectReferenceValue as Texture2D);
                                path.arraySize = points.Length;
                                for (int j = 0; j < points.Length; j++)
                                    path.GetArrayElementAtIndex(j).vector2Value = points[j];
                                error = null;
                            }
                            catch (Exception e)
                            {
                                serializedObject.Update();
                                error = e.Message;
                                Repaint();
                                return;
                            }
                        }
                        var rect = GUILayoutUtility.GetAspectRect((float)image.width / image.height);
                        GUI.DrawTexture(rect, image);
                        if (path.arraySize >= 3 && Event.current.type == EventType.Repaint)
                        {
                            var line = new Vector3[path.arraySize + 1];
                            for (int j = 0; j < path.arraySize; j++)
                                line[j] = Rect.NormalizedToPoint(rect, path.GetArrayElementAtIndex(j).vector2Value);
                            line[^1] = line[0];
                            using (new Handles.DrawingScope(Color.magenta)) Handles.DrawAAPolyLine(2, line);
                        }
                    }
                    EditorGUILayout.PropertyField(cut.FindPropertyRelative("preview"), new GUIContent("미리보기"));
                    if (GUILayout.Button("이 절취선 설정 제거"))
                    {
                        cuts.DeleteArrayElementAtIndex(i);
                        break;
                    }
                }
                if (GUILayout.Button("사진 절취선 추가"))
                {
                    var menu = new GenericMenu();
                    var posts = Asset.CreateDefinition().posts;
                    foreach (var piece in posts.SelectMany(p => Enumerable.Range(0, p.PieceCount).Select(p.Piece))
                        .Where(p => p.Kind == ScrapKind.Image && Asset.cuts.All(c => c.postId != p.id)))
                        menu.AddItem(new GUIContent(piece.id), false, () =>
                        {
                            Undo.RecordObject(Asset, "사진 절취선 추가");
                            Asset.cuts = Asset.cuts.Append(new CuttableScrap { postId = piece.id, usePhoto = true }).ToArray();
                            EditorUtility.SetDirty(Asset);
                        });
                    if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent("추가할 사진 없음"));
                    menu.ShowAsContext();
                }
                break;
        }
        if (serializedObject.ApplyModifiedProperties() && StudioPreview.Selected == Asset)
            StudioPreview.Queue();
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        try
        {
            EditorGUILayout.LabelField("조회 · 검증",EditorStyles.boldLabel);
            if (GUILayout.Button("스테이지 검증"))
            {
                StageLibrary.Validate(Asset);
                error = null;
                Debug.Log($"[{Asset.stage.id}] 검증 통과",Asset);
            }
            previewView = StudioPreview.ViewPicker(previewView);
            if (GUILayout.Button("선택한 시점 미리보기"))
            {
                StageLibrary.Validate(Asset);
                StudioPreview.Choose(Asset);
                StudioPreview.Select(previewView);
                error = null;
            }
            if (StudioPreview.Selected == Asset)
                StudioPreview.ShowMessage();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("편집",EditorStyles.boldLabel);
            if (GUILayout.Button("문장 그림 관리")) WordArtEditor.Open(Asset);
            if (GUILayout.Button("다음 일차로 복제")) StageLibrary.Duplicate(Asset);
            if (GUILayout.Button(registered ? "등록 해제 · 초안으로 이동" : "캠페인에 등록") &&
                EditorUtility.DisplayDialog("스테이지 목록 변경",registered ?
                    "마지막 날짜를 초안으로 옮깁니다. 해당 날짜의 저장을 이어갈 수 없게 될 수 있습니다." :
                    "다음 날짜로 등록하고 빌드에 포함합니다.", "적용","취소"))
            {
                StageLibrary.ChangeRegistration(Asset,!registered);
                error = null;
            }
        }
        catch (Exception e) when (!(e is ExitGUIException)) { error = e.Message; }
        if (error != null) EditorGUILayout.HelpBox(error,MessageType.Error);
    }

    [MenuItem("Assets/Create/Kaoline/Stage")]
    static void NewStage() => StageLibrary.Duplicate(null);

    [MenuItem("Kaoline/Create Stage Copy")]
    public static void CreateStage()
    {
        StageLibrary.Duplicate(Selection.activeObject as StageAsset);
    }
}
