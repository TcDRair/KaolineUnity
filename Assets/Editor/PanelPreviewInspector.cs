using System;
using System.Collections.Generic;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

[CustomEditor(typeof(StudioPanel))]
internal sealed class PanelPreviewInspector : Editor
{
    static readonly Dictionary<string,PanelSample> samples = new();
    static readonly NightOutcome[] outcomes = { NightOutcome.Special, NightOutcome.Good, NightOutcome.Normal, NightOutcome.Bad };
    static readonly string[] endingLabels = outcomes.Select(NightScene.Title).ToArray();
    static readonly string[] periods = { "낮", "밤" };
    static readonly string[] tutorialViews = { "Guide", "MoveGuide", "EmojiGuide" };
    static readonly string[] tutorialLabels = { "가위로 스크랩", "스크랩 창 이동", "글쓰기 · 이모지" };

    internal static bool CanIsolate(StudioPanel part) => part.element is
        "layer-back-decor" or "profile" or "status" or "app" or "puzzle" or "editor" or
        "draft-panel" or "reply-panel" or "layer-front-surveillance" or "taskbar" or
        "day-summary" or "settings-panel" or "photo-panel" or "judgment" or "upload-result";

    internal static bool HasStats(StudioPanel part) =>
        part.element is "stage-screen" or "status" or "layer-front-surveillance";

    internal static string View(StudioPanel part, PanelSample sample) => part.element switch
    {
        "taskbar" => sample.night ? "Night" : "Day",
        "tutorial-layer" => tutorialViews[sample.tutorial],
        "judgment" => sample.success ? "Match" : "Miss",
        "ending-screen" => sample.outcome == NightOutcome.Special ? "Special" : "Ending",
        _ => part.view
    };

    internal static PanelSample Sample(StudioPanel part)
    {
        if (!samples.TryGetValue(part.element, out var sample))
        {
            sample = new PanelSample
            {
                followers = StudioPreview.Followers,
                suspicion = part.view == "Alert" ? 92 : StudioPreview.Suspicion,
                currentDay = StudioPreview.Selected ? StudioPreview.Selected.stage.day : 1
            };
            sample.selectedDay = sample.currentDay;
            samples.Add(part.element, sample);
        }
        return sample;
    }

    bool playing;
    double start;
    StudioPanel Part => (StudioPanel)target;

    void OnDisable() => Stop();
    void Stop()
    {
        EditorApplication.update -= Tick;
        playing = false;
    }

    void Tick()
    {
        if (!target || !StudioPreview.IsActive(Part) || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Stop();
            return;
        }
        var sample = Sample(Part);
        var total = MotionProfile.Load(StudioMotion.Tear).Total;
        sample.time = Mathf.Min(total,(float)(EditorApplication.timeSinceStartup - start));
        StudioPreview.Scrub(Part,sample.time);
        if (sample.time >= total) Stop();
        Repaint();
    }

    void Playback(PanelSample sample)
    {
        var total = MotionProfile.Load(StudioMotion.Tear).Total;
        EditorGUI.BeginChangeCheck();
        sample.time = EditorGUILayout.Slider("연출 시간 (초)",sample.time,0,total);
        bool changed = EditorGUI.EndChangeCheck();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(playing ? "일시정지" : "재생"))
            {
                if (playing) Stop();
                else
                {
                    if (sample.time >= total) sample.time = 0;
                    playing = true;
                    start = EditorApplication.timeSinceStartup - sample.time;
                    EditorApplication.update += Tick;
                }
            }
            if (GUILayout.Button("처음으로")) { sample.time = 0; changed = true; }
            if (GUILayout.Button("끝으로")) { sample.time = total; changed = true; }
        }
        if (changed) { Stop(); StudioPreview.Scrub(Part,sample.time); }
    }

    static void StagePicker(PanelSample sample)
    {
        var stages = StageLibrary.Registered.Where(s => s).OrderBy(s => s.stage.day).ToList();
        var selected = StudioPreview.Selected;
        if (selected && !stages.Contains(selected)) stages.Add(selected);
        if (sample.stage && !stages.Contains(sample.stage)) stages.Add(sample.stage);
        if (stages.Count == 0) return;
        var current = sample.stage ? sample.stage : selected;
        var index = Mathf.Max(0, stages.IndexOf(current));
        int next = EditorGUILayout.IntSlider("선택 스테이지",index + 1,1,stages.Count) - 1;
        if (next != index || current != stages[next])
        {
            sample.stage = stages[next];
            sample.pieceId = null;
        }
        var stage = stages[next];
        EditorGUILayout.LabelField($"{stage.stage.day}일 · {stage.stage.title}", EditorStyles.miniLabel);
    }

    static void PiecePicker(PanelSample sample)
    {
        var stage = sample.stage ? sample.stage : StudioPreview.Selected;
        if (!stage) return;
        try
        {
            var definition = stage.CreateDefinition();
            var choices = new ScrapSelection(definition.trend);
            var pieces = definition.posts.SelectMany(post =>
                Enumerable.Range(0,post.PieceCount).Select(post.Piece)).Where(choices.CanAdd).ToArray();
            var labels = new[] { "전체 정답" }.Concat(pieces.Select((piece,i) => $"{i+1} · {piece.id}")).ToArray();
            int index = Array.FindIndex(pieces,p => p.id == sample.pieceId) + 1;
            int next = EditorGUILayout.Popup("선택된 스크랩 번호",index,labels);
            sample.pieceId = next == 0 ? null : pieces[next-1].id;
        }
        catch (Exception e) { EditorGUILayout.HelpBox(e.Message,MessageType.Warning); }
    }

    static void DrawOptions(StudioPanel part, PanelSample sample)
    {
        if (part.element is "app" or "puzzle" or "editor" or "draft-panel" or "reply-panel"
            or "taskbar" or "day-summary" or "judgment" or "upload-result" or "tutorial-layer")
            StagePicker(sample);
        switch (part.element)
        {
            case "tutorial-layer":
                sample.tutorial = EditorGUILayout.Popup("튜토리얼",sample.tutorial,tutorialLabels);
                break;
            case "title-screen":
                sample.hasSave = EditorGUILayout.Toggle("세이브 데이터 있음",sample.hasSave);
                break;
            case "stage-screen":
                sample.currentDay = EditorGUILayout.IntSlider("현재 일자",sample.currentDay,1,StageLibrary.List.calendarDays);
                sample.selectedDay = EditorGUILayout.IntSlider("선택 일자",Mathf.Min(sample.selectedDay,sample.currentDay),1,sample.currentDay);
                break;
            case "app": sample.scroll = EditorGUILayout.Slider("피드 스크롤 (%)",sample.scroll*100,0,100)/100; break;
            case "puzzle": PiecePicker(sample); break;
            case "taskbar": sample.night = EditorGUILayout.Popup("시간대",sample.night ? 1 : 0,periods) == 1; break;
            case "ending-screen": sample.outcome = outcomes[EditorGUILayout.Popup("엔딩 분기",Array.IndexOf(outcomes,sample.outcome),endingLabels)]; break;
            case "judgment": sample.success = EditorGUILayout.Toggle("판정 성공", sample.success); break;
            case "upload-result": sample.bonus = EditorGUILayout.Toggle("보너스 적용", sample.bonus); break;
        }
        if (HasStats(part))
        {
            sample.followers = Mathf.Max(0,EditorGUILayout.IntField("팔로워",sample.followers));
            sample.suspicion = EditorGUILayout.IntSlider("의심도",sample.suspicion,0,100);
        }
    }

    public override void OnInspectorGUI()
    {
        var part = Part;
        var sample = Sample(part);
        bool solo = StudioPreview.IsActive(part) && StudioPreview.Solo == part.element;
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            bool controls = part.element is not ("profile" or "layer-back-decor" or "photo-panel" or "settings-panel" or "desktop-frame");
            if (controls)
            {
                EditorGUILayout.LabelField("미리보기 설정", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("Game 뷰에만 반영됩니다. 스테이지와 세이브는 변경되지 않습니다.",MessageType.None);
                EditorGUI.BeginChangeCheck();
                DrawOptions(part,sample);
                if (EditorGUI.EndChangeCheck()) StudioPreview.Inspect(part,sample,solo);
                if (part.element == "day-summary") Playback(sample);
                if (GUILayout.Button("미리보기 초기화"))
                {
                    Stop();
                    samples.Remove(part.element);
                    StudioPreview.Inspect(part,Sample(part),solo);
                }
            }
            if (CanIsolate(part))
            {
                EditorGUILayout.LabelField("조회",EditorStyles.boldLabel);
                if (GUILayout.Button(solo ? "전체 구성으로 복귀" : "이 패널만 보기"))
                    StudioPreview.Inspect(part,sample,!solo);
            }
            StudioPreview.ShowMessage();
        }
        if (part.element == "tutorial-layer") return;
        EditorGUILayout.LabelField("편집", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.ObjectField("원본",part.source,typeof(VisualTreeAsset),false);
        if (!part.source) EditorGUILayout.HelpBox("패널 원본 연결을 확인하세요.",MessageType.Error);
        else if (GUILayout.Button("UI Builder 열기")) AssetDatabase.OpenAsset(part.source);
    }
}
