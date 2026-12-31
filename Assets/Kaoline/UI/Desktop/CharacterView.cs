using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    internal sealed class CharacterView
    {
        readonly CharacterPortraits portraits = Resources.Load<CharacterPortraits>("Kaoline/CharacterPortraits");

        internal void Refresh(VisualElement profile, StageRun run, bool? combination = null)
        {
            if (!portraits || profile == null) return;
            var replies = run.ReplyOrder;
            var grade = run.IsEvening && replies.Count > 0
                ? run.Result(replies[replies.Count - 1]).grade : Judgment.None;
            var texture = portraits.Resolve(run.IsEvening, grade, combination);
            var face = profile.Q<Image>("character-portrait");
            if (!texture)
            {
                face?.RemoveFromHierarchy();
                return;
            }
            if (face == null)
            {
                face = new Image { name = "character-portrait", pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
                var light = profile.Q(className: "art-ProfileSpotlight");
                profile.Insert(light == null ? 0 : profile.IndexOf(light) + 1, face);
            }
            face.image = texture;
        }
    }
}
