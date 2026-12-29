using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class DraftView
    {
        internal static void StyleScroll(ScrollView scroll)
        {
            scroll.verticalScroller.lowButton.style.display = DisplayStyle.None;
            scroll.verticalScroller.highButton.style.display = DisplayStyle.None;
            scroll.verticalScroller.slider.Q("unity-dragger").AddToClassList("art-ScrollThumb");
        }

        public static VisualElement Build(StageArt art, StageRun run, ReaderNavigation nav,
            Button photo, Action submit, Action<string> onPick)
        {
            var stage = run.Stage;
            var selected = nav.Draft;
            var panel = art.Panels.Content("DraftScreen");
            panel.name = "draft-panel";
            var card = panel.Q(className: "art-InputCard");
            panel.Add(card);
            card.Add(art.Picture("Media/" + stage.avatar, "draft-avatar"));
            var entry = new ScrollView(ScrollViewMode.Vertical) { name = "draft-entry" };
            var symbols = Box("draft-symbols");
            symbols.name = "symbols";
            StyleScroll(entry);
            entry.Add(symbols);
            card.Add(entry);
            card.Add(photo);
            var tools = Box("draft-tools");
            tools.Add(Box("art-PhotoIcon"));
            tools.Add(Box("art-SmileIcon"));
            tools.Add(Box("spacer"));
            var count = Text("", "draft-count", "draft-count");
            tools.Add(count);
            tools.Add(Box("art-CountRing"));
            card.Add(tools);
            card.Add(Control("", submit, "art-Send", "submit-face"));

            var preview = panel.Q(className: "art-BigPreview");
            panel.Add(preview);
            var big = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            preview.Add(big);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "option-scroll" };
            StyleScroll(scroll);
            var grid = Box("draft-grid");
            grid.name = "options";
            scroll.Add(grid);
            panel.Add(scroll);
            var pad = panel.Q(className: "art-EmojiPad");
            panel.Add(pad);
            var emojis = Box("emoji-grid");
            pad.Add(emojis);
            var tabs = Box("emoji-tabs");
            pad.Add(tabs);
            var erase = Control("", null, "art-Erase", "undo-symbol");
            var hint = Text("", "draft-caption", "draft-caption");
            hint.pickingMode = PickingMode.Ignore;
            var buttons = new List<Button>();
            var categories = new List<Button>();
            string category = "Face";
            var recent = new HashSet<string>(selected);

            void Filter(string key)
            {
                category = key;
                foreach (var tab in categories) tab.EnableInClassList("selected-tab", tab.name == "tab-" + key);
                foreach (var cell in emojis.Children())
                {
                    var id = (string)cell.userData;
                    bool visible = key switch
                    {
                        "Recent" => recent.Contains(id),
                        "Food" => id.Contains("Pudding") || id.Contains("Cake") || id.Contains("Berry") || id.Contains("Cup") || id.Contains("Spoon"),
                        "Heart" => id.Contains("Heart") || id.Contains("Cry") || id.Contains("Laugh"),
                        "Star" => id.Contains("Star") || id.Contains("Fire") || id.Contains("Drop") || id.Contains("Moon"),
                        _ => true
                    };
                    cell.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }

            void Remove(int index)
            {
                if (index < 0) return;
                selected.RemoveAt(index);
                Refresh();
            }

            void ShowFace(Face face)
            {
                big.image = face == null ? null : art.Load("Words/" + face.words);
            }

            void ClearHint()
            {
                hint.style.display = DisplayStyle.None;
                ShowFace(selected.Count == 0 ? null : stage.FindFace(selected[selected.Count - 1]));
            }

            void Refresh()
            {
                ClearHint();
                count.text = $"{selected.Count}/{StageDefinition.UploadLimit}";
                erase.SetEnabled(selected.Count > 0);
                symbols.Clear();
                for (int i = 0; i < selected.Count; i++)
                {
                    int index = i;
                    var face = stage.FindFace(selected[i]);
                    var remove = Control("", () => Remove(index), "draft-token", "remove-" + i);
                    remove.Add(art.Picture("Words/" + face.words, "token-image"));
                    remove.style.width = face.emoji ? 36 : 86;
                    symbols.Add(remove);
                }
                var cursor = Box("draft-cursor");
                symbols.Add(cursor);
                cursor.schedule.Execute(() => entry.ScrollTo(cursor));
                foreach (var button in buttons)
                {
                    button.EnableInClassList("chosen", selected.Contains((string)button.userData));
                    bool available = run.Available(stage.FindFace((string)button.userData));
                    button.EnableInClassList("face-locked", !available);
                    button.SetEnabled(available && selected.Count < StageDefinition.UploadLimit);
                }
                Filter(category);
            }

            foreach (var face in stage.faces)
            {
                if (!run.Listed(face)) continue;
                var cell = Control("", () =>
                {
                    if (!run.Available(face) || selected.Count >= StageDefinition.UploadLimit) return;
                    recent.Add(face.id);
                    selected.Add(face.id);
                    onPick(face.id);
                    Refresh();
                }, face.emoji ? "emoji-cell" : "draft-cell", "face-" + face.id);
                cell.userData = face.id;
                buttons.Add(cell);
                cell.Add(art.Picture("Words/" + face.words, "cell-image"));
                if (!run.Available(face)) cell.Add(Text("미발견", "locked-caption"));
                void Hover()
                {
                    ShowFace(face);
                    FacePicker.ShowHint(panel, cell, face, hint);
                }
                cell.RegisterCallback<PointerEnterEvent>(_ => Hover());
                cell.RegisterCallback<PointerLeaveEvent>(_ => ClearHint());
                cell.RegisterCallback<FocusInEvent>(_ => Hover());
                cell.RegisterCallback<FocusOutEvent>(_ => ClearHint());
                (face.emoji ? emojis : grid).Add(cell);
            }
            foreach (var key in new[] { "Face", "Recent", "Heart", "Star", "Food" })
            {
                var tab = Control("", () => Filter(key), "emoji-tab art-Tab" + key, "tab-" + key);
                tabs.Add(tab);
                categories.Add(tab);
            }
            erase.clicked += () => Remove(selected.Count - 1);
            tabs.Add(erase);
            // The feed may still be visible while the composer is open.
            void OnDiscovery(Message _, IReadOnlyList<Face> found) => Refresh();
            panel.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                run.Discovered += OnDiscovery;
                Refresh();
            });
            panel.RegisterCallback<DetachFromPanelEvent>(_ => run.Discovered -= OnDiscovery);
            Refresh();
            if (run.ShowGuide && !nav.EmojiGuideSeen && run.Upload == null)
                TutorialGuide.Emoji(panel, pad, run, nav);
            panel.Add(hint);
            return panel;
        }
    }
}
