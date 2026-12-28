using UnityEngine;

namespace Kaoline
{
    public sealed class CampaignStages : ScriptableObject
    {
        [HideInInspector] public StageAsset[] stages = System.Array.Empty<StageAsset>();
    }
}
