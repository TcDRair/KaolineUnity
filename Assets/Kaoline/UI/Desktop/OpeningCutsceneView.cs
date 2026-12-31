using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed partial class DesktopController
    {
        VisualElement SetupWindow(string caption, string id)
        {
            var panel = Window(caption, "setup-window");
            panel.name = id;
            panel.style.backgroundImage = art.Load("Art/Samples/Sample_TempModalFrame");
            return panel;
        }

        private void OpeningCutscene()
        {
            var panel = SetupWindow("오프닝", "opening");
            var line = Text("조용하던 화면에 알림이 하나 도착했다.", "setup-line");
            int page = 0;
            void Finish()
            {
                overlay.Close(false);
                NicknamePrompt();
            }
            var scene = Control("", () =>
            {
                if (++page == 1) line.text = "새로운 계정에 어떤 이름을 붙여 볼까?";
                else Finish();
            }, "setup-scene", "opening-next");
            scene.Add(art.Picture("Art/Samples/Sample_MascotIcon", "setup-mascot"));
            scene.Add(line);
            panel.Add(scene);
            var keys = Box("notice-keys");
            keys.Add(Control("건너뛰기", Finish, "quiet", "opening-skip"));
            panel.Add(keys);
            sound?.Music(Bgm.Opening);
            overlay.Show(panel, scene, false);
        }
    }
}
