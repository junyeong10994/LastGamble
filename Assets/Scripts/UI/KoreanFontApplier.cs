using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>시작할 때 자식의 모든 Text에 한국어 글꼴을 적용한다 (Canvas에 붙인다).</summary>
    public sealed class KoreanFontApplier : MonoBehaviour
    {
        private void Awake()
        {
            Apply();
        }

        public void Apply()
        {
            Font font = UIFonts.Korean;
            foreach (Text text in GetComponentsInChildren<Text>(true))
            {
                text.font = font;
            }
        }
    }
}
