using System.Text.RegularExpressions;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class PlayerName
    {
        internal const int Limit = 10;
        internal static bool Valid(string name) => !string.IsNullOrEmpty(name) && name.Length <= Limit &&
            !Regex.IsMatch(name, @"[^가-힣ㄱ-ㅎㅏ-ㅣa-zA-Z0-9_.-]");
    }

    internal sealed partial class DesktopController
    {
        private void NicknamePrompt()
        {
            sound?.Music(Bgm.Title);
            var panel = SetupWindow("닉네임 정하기", "nickname");
            var body = Box("setup-body");
            body.Add(Text("어떤 이름으로 활동할까요?", "setup-line"));
            var field = new TextField { name = "nickname-input", value = "kaoline" };
            field.AddToClassList("setup-input");
            body.Add(field);
            var help = Text("", "setup-help", "nickname-help");
            body.Add(help);
            panel.Add(body);
            var keys = Box("notice-keys");
            var ok = Control("확인", () =>
            {
                var name = field.value.Trim(' ');
                if (!PlayerName.Valid(name)) return;
                overlay.Close(false);
                NewCalendar(name);
            }, "primary", "nickname-ok");
            keys.Add(ok);
            panel.Add(keys);
            void Validate(string value)
            {
                string name = value.Trim(' ');
                bool valid = PlayerName.Valid(name);
                ok.SetEnabled(valid);
                help.EnableInClassList("invalid", !valid);
                help.text = valid ? "@" + name : $"한글, 영문, 숫자, _ . - 만 1~{PlayerName.Limit}자로 입력해 주세요.";
            }
            field.RegisterValueChangedCallback(e => Validate(e.newValue));
            Validate(field.value);
            overlay.Show(panel, field, false);
            field.SelectAll();
        }
    }
}
