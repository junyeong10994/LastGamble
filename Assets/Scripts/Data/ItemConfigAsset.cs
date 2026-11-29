using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Data
{
    /// <summary>아이템 지급 확률·보유 한도 (CLAUDE.md 4-8). 에디터에서 조정한다 (Assets/Data/ItemConfig.asset).</summary>
    [CreateAssetMenu(menuName = "Last Gamble/Item Config", fileName = "ItemConfig")]
    public sealed class ItemConfigAsset : ScriptableObject
    {
        [Header("매 판 지급 확률 (합이 1이 아니어도 비율로 계산)")]
        [SerializeField, Min(0f)] private float cigarette = 0.3f;
        [Tooltip("각성제 (박카스에서 이름·효과 변경): 이겨서 쏠 때 방아쇠 +1")]
        [SerializeField, Min(0f)] private float stimulant = 0.5f;
        [SerializeField, Min(0f)] private float lighter = 0.2f;

        [Header("보유 칸 (기본 3. 꽉 차면 가진 것과 바꾸거나 받지 않는다. 0 = 제한 없음)")]
        [SerializeField, Min(0)] private int maxHeld = ItemConfig.DefaultMaxHeld;

        public ItemConfig ToConfig()
        {
            return new ItemConfig(cigarette, stimulant, lighter, maxHeld);
        }
    }
}
