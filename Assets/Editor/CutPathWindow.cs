using System;
using System.Collections.Generic;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;

internal sealed class CutPathWindow : EditorWindow
{
    [SerializeField] StageAsset asset;
    [SerializeField] string pieceId;
    [SerializeField] Vector2[] points;
    readonly StageArt art = new();
    Texture2D source;
    CuttableScrap preview;
    List<ScrapPiece> pieces;
    int drag = -1;
    float zoom = 1;
    Vector2 scroll;
    string message;
    bool changed;

    internal static void Open(StageAsset value)
    {
        var window = GetWindow<CutPathWindow>("절취선 편집");
        if (window.CanLeave()) window.Load(value,window.asset == value ? window.pieceId : null);
        window.minSize = new Vector2(420,500);
        window.Show();
    }

    void OnEnable() => Undo.undoRedoPerformed += Reload;
    void OnDisable()
    {
        Undo.undoRedoPerformed -= Reload;
        art.ReleaseCuts();
    }

    bool CanLeave() => !changed || EditorUtility.DisplayDialog("절취선 편집","적용하지 않은 경로를 버릴까요?","버리기","계속 편집");
    void Reload()
    {
        if (!asset) return;
        Load(asset,pieceId);
        Repaint();
    }

    void Load(StageAsset value,string selected)
    {
        var definition = value.CreateDefinition();
        pieces = definition.posts.SelectMany(post => Enumerable.Range(0,post.PieceCount).Select(post.Piece)).ToList();
        var piece = pieces.FirstOrDefault(p => p.id == selected) ?? pieces.FirstOrDefault()
            ?? throw new FormatException("피드에 게시물을 추가하세요.");
        asset = value;
        pieceId = piece.id;
        art.Bind(definition);
        source = art.Load(piece.Kind == ScrapKind.Image ? "Media/" + piece.media : "Words/" + piece.words);
        if (!source) throw new FormatException("원본 그림 누락 " + pieceId);
        preview = art.Cut(piece);
        points = CuttableScrap.Outline(preview,Vector2.one);
        changed = false;
        drag = -1;
        message = "";
    }

    static int NearestEdge(Vector2[] line,Vector2 point)
    {
        float best = float.MaxValue;
        int index = 0;
        for (int i = 0; i < line.Length; i++)
        {
            var a = line[i];
            var v = line[(i+1)%line.Length] - a;
            var closest = a + v * Mathf.Clamp01(Vector2.Dot(point-a,v)/Mathf.Max(0.00001f,v.sqrMagnitude));
            var distance = (point-closest).sqrMagnitude;
            if (distance < best) { best = distance; index = i; }
        }
        return index + 1;
    }

    void Edit(Rect rect)
    {
        GUI.DrawTexture(rect,source,ScaleMode.StretchToFill);
        var e = Event.current;
        var pixels = points.Select(p => rect.position + Vector2.Scale(p,rect.size)).ToArray();
        if (e.type == EventType.Repaint)
        {
            Handles.BeginGUI();
            Handles.color = new Color(1,.18f,.48f);
            Handles.DrawAAPolyLine(3,pixels.Append(pixels[0]).Select(p => (Vector3)p).ToArray());
            foreach (var p in pixels) Handles.DrawSolidDisc(p,Vector3.forward,4);
            Handles.EndGUI();
        }
        var mouse = e.mousePosition;
        if (e.type == EventType.MouseDown && rect.Contains(mouse))
        {
            drag = Array.FindIndex(pixels,p => Vector2.Distance(p,mouse) <= 9);
            if (e.button == 1)
            {
                if (drag >= 0 && points.Length > 3)
                {
                    var list = points.ToList();
                    list.RemoveAt(drag);
                    points = list.ToArray();
                    changed = true;
                    UpdatePreview();
                }
                drag = -1;
            }
            else if (drag < 0)
            {
                drag = NearestEdge(pixels,mouse);
                var list = points.ToList();
                list.Insert(drag,Rect.PointToNormalized(rect,mouse));
                points = list.ToArray();
                changed = true;
            }
            e.Use();
            Repaint();
        }
        if (e.type == EventType.MouseDrag && drag >= 0)
        {
            points[drag] = Rect.PointToNormalized(rect,mouse);
            changed = true;
            e.Use();
            Repaint();
        }
        if (e.rawType == EventType.MouseUp && drag >= 0)
        {
            drag = -1;
            UpdatePreview();
            Repaint();
        }
    }

    void UpdatePreview()
    {
        art.ReleaseCuts();
        var piece = pieces.First(p => p.id == pieceId);
        var cut = new CuttableScrap { postId = pieceId, path = points, usePhoto = piece.Kind == ScrapKind.Image };
        if (piece.clue != null) piece.clue.cut = cut;
        else piece.post.cut = cut;
        preview = cut.ValidPath ? art.Cut(piece) : null;
        message = preview == null ? "유효한 점이 세 개 이상 필요합니다." : "";
    }

    void Apply()
    {
        var items = asset.cuts.ToList();
        var cut = items.Find(c => c.postId == pieceId);
        if (cut != null && (cut.hole || cut.piece || cut.preview) &&
            !EditorUtility.DisplayDialog("수동 이미지 연결","자동 생성 결과를 사용하려면 이 단서의 수동 조각·구멍·미리보기 연결을 해제합니다. 원본 파일은 유지합니다.","경로 적용","취소")) return;
        Undo.RecordObject(asset,"절취선 적용");
        if (cut == null) { cut = new CuttableScrap { postId = pieceId }; items.Add(cut); }
        cut.path = points.ToArray();
        cut.hole = cut.piece = cut.preview = null;
        cut.usePhoto = pieces.First(p => p.id == pieceId).Kind == ScrapKind.Image;
        cut.ellipse = false;
        asset.cuts = items.ToArray();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
        changed = false;
        StudioPreview.Queue();
        ShowNotification(new GUIContent("적용 완료 · Ctrl+Z로 복구"));
    }

    public static void Verify()
    {
        var window = CreateInstance<CutPathWindow>();
        try
        {
            int checkedCount = 0;
            foreach (var asset in StageLibrary.Registered)
            {
                window.Load(asset,null);
                foreach (var piece in window.pieces.ToArray())
                {
                    window.Load(asset,piece.id);
                    window.points[0] = Vector2.Lerp(window.points[0],Vector2.one*.5f,.02f);
                    window.UpdatePreview();
                    if (!window.preview.piece || !window.preview.hole)
                        throw new Exception("그림 생성 실패 " + piece.id);
                    checkedCount++;
                }
            }
            Debug.Log("Cut previews PASS " + checkedCount);
        }
        finally { DestroyImmediate(window); }
    }

    void OnGUI()
    {
        if (!asset) { EditorGUILayout.HelpBox("스테이지 Inspector에서 절취선 편집을 여세요.",MessageType.Info); return; }
        if (pieces == null || !source) Reload();
        int current = pieces.FindIndex(p => p.id == pieceId);
        int index = EditorGUILayout.Popup(asset.stage.title,current,pieces.Select(p => p.id+" · "+p.Kind).ToArray());
        if (index != current && CanLeave()) Load(asset,pieces[index].id);
        EditorGUILayout.LabelField("클릭으로 점 추가 · 드래그로 이동 · 우클릭으로 삭제");
        zoom = EditorGUILayout.Slider("확대",zoom,1,4);
        scroll = EditorGUILayout.BeginScrollView(scroll,GUILayout.Height(position.height*.48f));
        float fit = Mathf.Min((position.width-60)/source.width,(position.height*.48f-42)/source.height)*zoom;
        var rect = GUILayoutUtility.GetRect(source.width*fit+20,source.height*fit+20,GUILayout.ExpandWidth(false));
        Edit(new Rect(rect.x+10,rect.y+10,source.width*fit,source.height*fit));
        EditorGUILayout.EndScrollView();
        using (new EditorGUILayout.HorizontalScope())
        {
            foreach (var tex in new[] { preview?.hole, preview?.piece })
            {
                var r = GUILayoutUtility.GetRect(100,110,GUILayout.ExpandWidth(true));
                if (tex) GUI.DrawTexture(r,tex,ScaleMode.ScaleToFit);
            }
        }
        if (message != "") EditorGUILayout.HelpBox(message,MessageType.Warning);
        using (new EditorGUI.DisabledScope(!changed || preview == null || drag >= 0))
            if (GUILayout.Button("절취선 적용")) Apply();
        if (GUILayout.Button("저장된 경로로 복원") && CanLeave()) Reload();
    }
}
