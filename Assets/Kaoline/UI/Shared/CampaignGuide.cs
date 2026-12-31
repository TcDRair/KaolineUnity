using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    // Lives for one desktop mount. Only completed prompts survive a save.
    internal sealed class CampaignGuide
    {
        readonly VisualElement root;
        readonly StageArt art;
        readonly GameSession session;
        StageRun Run => session.Run;
        readonly Queue<Action> pending = new();
        VisualElement layer, action;
        string current;
        bool cutting;

        internal CampaignGuide(VisualElement root, StageArt art, GameSession session)
        {
            this.root = root;
            this.art = art;
            this.session = session;
            var frame = root.Q("desktop-frame");
            root.RegisterCallback<PointerDownEvent>(Click, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
            root.RegisterCallback<WheelEvent>(Wheel, TrickleDown.TrickleDown);
            Run.Discovered += Discover;
            void Release(DetachFromPanelEvent evt)
            {
                frame.UnregisterCallback<DetachFromPanelEvent>(Release);
                root.UnregisterCallback<PointerDownEvent>(Click, TrickleDown.TrickleDown);
                root.UnregisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
                root.UnregisterCallback<WheelEvent>(Wheel, TrickleDown.TrickleDown);
                Run.Discovered -= Discover;
                // Clear() detaches siblings after removing them from the child list.
                if (layer != null && root.IndexOf(layer) >= 0) layer.RemoveFromHierarchy();
                layer = action = null;
            }
            frame.RegisterCallback<DetachFromPanelEvent>(Release);
        }

        void Click(PointerDownEvent evt) => Intercept(evt);
        void Submit(NavigationSubmitEvent evt) => Intercept(evt);
        void Wheel(WheelEvent evt)
        {
            if (layer != null) evt.StopImmediatePropagation();
        }

        void Intercept(EventBase evt)
        {
            if (layer == null || cutting) return;
            var hit = evt.target as VisualElement;
            if (root.Q("debug-settings-layer")?.Contains(hit) == true) return;
            if (action != null && (hit == action || action.Contains(hit))) return;
            evt.StopImmediatePropagation();
            if (action == null) Finish();
        }

        void Finish(bool remember = true)
        {
            if (layer == null) return;
            layer.RemoveFromHierarchy();
            layer = action = null;
            if (remember && Run.SeenTutorials.Add(current)) SaveService.TrySave(session);
            current = null;
            if (pending.Count > 0) pending.Dequeue()();
        }

        void Tell(string id, string text, VisualElement target = null, Button required = null)
        {
            if (Run.SeenTutorials.Contains(id)) return;
            void Present()
            {
                current = id;
                action = required;
                layer = Box("tutorial-layer");
                layer.styleSheets.Add(Resources.Load<StyleSheet>("Kaoline/Layout"));
                layer.StretchToParentSize();
                layer.name = "lesson-" + id;
                layer.pickingMode = PickingMode.Ignore;
                root.Add(layer);
                var frame = Box("lesson-frame");
                frame.pickingMode = PickingMode.Ignore;
                if (target != null) layer.Add(frame);
                var bubble = MascotTooltip.Create(art, text, "lesson-copy");
                bubble.AddToClassList("lesson");
                if (text.Length > 0) layer.Add(bubble);
                var notice = root.Q("discovery-notice");
                var doll = id == "doll" ? art.Cut(Run.Stage.FindPiece("photo1")) : null;
                void Track()
                {
                    float x = (root.layout.width - 482) / 2, y = notice?.panel == null ? 48 : 126;
                    if (target != null)
                    {
                        var r = root.WorldToLocal(target.worldBound);
                        if (doll != null) r = ScrapCut.CutBounds((Image)target, doll, root);
                        frame.style.left = r.xMin - 5;
                        frame.style.top = r.yMin - 5;
                        frame.style.width = r.width + 10;
                        frame.style.height = r.height + 10;
                        frame.style.opacity = .72f + .28f * Mathf.Cos(Time.unscaledTime * 6);
                        x = r.xMin > 512 ? r.xMin - 502 : r.xMax + 20;
                        y = Mathf.Clamp(r.center.y - 62, 12, root.layout.height - 140);
                    }
                    bubble.style.left = Mathf.Clamp(x, 10, root.layout.width - 492);
                    bubble.style.top = y;
                }
                layer.schedule.Execute(Track).Every(1);
                if (target != null)
                {
                    var scroll = target.GetFirstAncestorOfType<ScrollView>();
                    if (scroll != null) layer.schedule.Execute(() =>
                    {
                        if (target.panel != null) scroll.ScrollTo(id == "scissors" ? root.Q("post-R2") : target);
                    });
                }
                if (required == null) return;
                required.Focus();
                void Done()
                {
                    if (id == "doll") { cutting = true; return; }
                    Finish(id != "scissors");
                    if (id == "scissors") Doll();
                }
                required.clicked += Done;
                layer.RegisterCallback<DetachFromPanelEvent>(_ => required.clicked -= Done);
            }
            if (layer == null) Present();
            else pending.Enqueue(Present);
        }

        void Doll()
        {
            var button = root.Q<Button>("connect-photo1");
            Tell("doll", "", root.Q("piece-photo1"), button);
        }

        internal void Start()
        {
            if (Run.IsEvening) { Night(); return; }
            if (session.Reader.Page == Page.Draft) { Draft(); return; }
            if (!Run.CanConnect) return;
            switch (Run.Stage.day)
            {
                case 1:
                    Tell("intro", "SNS를 탐색하면서 업로드 소재를 찾아보자!");
                    Tell("intro-cut", "흥미로운 게시물은 가위 표시를 눌러 스크랩할 수 있어~!");
                    var scissors = root.Q<Button>("toggle-cut-R2");
                    if (!Run.SeenTutorials.Contains("doll") && scissors != null)
                        Tell("scissors", "이 인형 귀엽네~! 스크랩해 볼까?", scissors.Q(className: "scissors"), scissors);
                    else if (Run.SeenTutorials.Contains("doll")) ScrapHelp();
                    if (Run.Available(Run.Stage.FindFace("BUN"))) Discovery();
                    break;
                case 2:
                    var slot = root.Q(className: "art-SlotTextEmpty") ?? root.Q("scrap-2");
                    Tell("text", "이렇게 조그만 칸은 흥미로운 텍스트를 스크랩할 수 있어~", slot);
                    Tell("text-tip", "못 읽는 글자 말고, 구별할 수 있는 것들만 잘 스크랩해보자~!", slot);
                    break;
                case 3:
                    var tag = root.Q(className: "hashtag-token");
                    Tell("tag", "이건 어떤 게시물들에서 공통적으로 보이는 단서인 것 같아~", tag);
                    Tell("tag-tip", "읽을 수는 없지만, 어떤 의미일지 생각해보자~!", tag);
                    break;
            }
        }

        internal void Attached()
        {
            if (current != "doll") return;
            cutting = false;
            Finish();
            ScrapHelp();
        }

        void ScrapHelp()
        {
            Tell("scrapped", "스크랩에 성공했어!", root.Q("scrap-1"));
            Tell("write", "적당한 소재 조합을 잘 찾으면 게시물을 업로드할 수 있어~!", root.Q("write-scraps"));
        }

        void Discover(Message message, IReadOnlyList<Face> faces)
        {
            if (Run.Stage.day == 1 && message is Post) Discovery();
        }

        void Discovery() => Tell("discovery", "피드에서 새로운 카오모지를 배울 수도 있어!\n피드를 꼼꼼히 살펴보자~!");

        internal void Judge(bool matched, Button next)
        {
            if (Run.Stage.day != 1) return;
            if (matched) Tell("match", "좋은 조합을 발견했네! 축하해~", next, next);
            else Tell("miss", "이런 조합은 의미가 없는 것 같아… 다시 해 볼까?", next, next);
        }

        internal void Draft()
        {
            if (Run.Stage.day != 1) return;
            Tell("keyboard", "귀여운 카오모지와 이모지들을 활용해 게시물을 작성해보자!", root.Q("option-scroll"));
            Tell("rabbit", "사진과 관련 있는 카오모지를 잘 활용하면 좋은 일이 있을지도?", root.Q("face-BUN"));
        }

        internal void Night()
        {
            if (Run.Stage.day != 1) return;
            Tell("night", "밤에는 팬들의 댓글에 답장해줘야 해!");
            Tell("emotion", "팬들이 어떤 감정으로 댓글을 다는지 잘 생각해보고");
            Tell("natural", "들키지 않게 <color=#c71b43>자연스러운 반응</color>을 해주자.");
            Tell("copy", "<color=#c71b43>그냥 팬의 댓글을 따라하기만 하는 건 부자연스럽게 보일 수 있으니 조심해</color>");
            Answer();
        }

        internal static string Reaction(Judgment grade) => grade switch
        {
            Judgment.Super => "완벽해!!",
            Judgment.Good => "나쁘지 않은걸~",
            Judgment.Wrong => "감정을 이해하는 데에 실패했네… 이런 일이 반복되면 정체를 들킬 수 있으니 주의해야 해.",
            _ => throw new ArgumentOutOfRangeException(nameof(grade))
        };

        internal void Answer()
        {
            if (Run.Stage.day != 1 || Run.ReplyOrder.Count == 0) return;
            Tell("grade", Reaction(Run.Result(Run.ReplyOrder[0]).grade));
            if (Run.Complete) Tell("end", "정말 수고 많았어! 앞으로도 힘내자~");
        }
    }
}
