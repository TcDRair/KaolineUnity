using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Kaoline;
using UnityEditor;
using UnityEngine;

internal sealed class WordArtEditor : EditorWindow
{
    const string Folder = StudioSetup.Folder + "Words/";
    const string FileName = StudioSetup.Folder + "WordIndex.json";
    string textValue = "", filter = "", key = "";
    Texture2D image;
    Vector2 scroll;
    WordIndex index;
    void OnEnable() => index = StageCatalog.Read<WordIndex>("WordIndex");

    void OnGUI()
    {
        EditorGUILayout.LabelField("문장 그림 · 원문 대조",EditorStyles.boldLabel);
        image = (Texture2D)EditorGUILayout.ObjectField("Words 폴더 PNG",image,typeof(Texture2D),false);
        if (image)
        {
            var path = AssetDatabase.GetAssetPath(image);
            if (path != Folder + image.name + ".png")
                EditorGUILayout.HelpBox("Assets/Resources/Kaoline/Words 아래의 PNG를 선택하세요.",MessageType.Warning);
            else
            {
                if (key != image.name)
                {
                    key = image.name;
                    textValue = index.entries.FirstOrDefault(x => x.key == key)?.body ?? "";
                }
                GUILayout.Label(image,GUILayout.Height(64));
                textValue = EditorGUILayout.TextField("원문",textValue);
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(textValue)))
                if (GUILayout.Button("원문과 그림 확인 후 등록") &&
                    EditorUtility.DisplayDialog(key,"그림과 원문을 확인했나요? 이 키를 쓰는 모든 스테이지에 적용됩니다.","확인","취소"))
                {
                    OnEnable();
                    using var sha = SHA256.Create();
                    var entry = index.entries.FirstOrDefault(x => x.key == key);
                    if (entry == null)
                    {
                        entry = new WordEntry { key = key };
                        index.entries = index.entries.Append(entry).ToArray();
                    }
                    entry.body = textValue;
                    entry.sha256 = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","");
                    File.WriteAllText(FileName,JsonUtility.ToJson(index,true) + "\n");
                    AssetDatabase.ImportAsset(FileName);
                    ShowNotification(new GUIContent("등록 완료 · 스테이지 원문도 대조하세요"));
                }
            }
        }
        filter = EditorGUILayout.TextField("키 또는 원문 검색",filter);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var row in index.entries)
        {
            if (!(row.key + row.body).Contains(filter)) continue;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + row.key + ".png");
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(texture,GUILayout.Width(72),GUILayout.Height(32));
                if (GUILayout.Button(row.key + "   " + row.body,GUILayout.Height(32))) image = texture;
                if (GUILayout.Button("키 복사",GUILayout.Width(64))) EditorGUIUtility.systemCopyBuffer = row.key;
            }
        }
        EditorGUILayout.EndScrollView();
    }
}
