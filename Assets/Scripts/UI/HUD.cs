using LastGamble.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 최소한의 화면 정보: 상대, 판 번호, 선/후, 판돈, 양쪽 촛불, 행동 기록, 판정 결과 (CLAUDE.md 6-4, 11-2).
    /// 주 정보는 테이블 위 촛불로 보여 주므로 글씨는 작게 둔다.
    /// </summary>
    public sealed class HUD : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text opponentText;
        [SerializeField] private Text handInfoText;
        [SerializeField] private Text potText;
        [SerializeField] private Text candleText;
        [SerializeField] private Text actionText;
        [SerializeField] private Text resultText;

        public void SetVisible(bool visible)
        {
            if (root != null)
            {
                root.SetActive(visible);
            }
        }

        public void SetOpponent(string name)
        {
            opponentText.text = name;
        }

        public void SetHandInfo(int handNumber, Seat first)
        {
            handInfoText.text = handNumber + "번째 판 · " + (first == Seat.Player ? "내가 선" : "상대가 선");
        }

        public void SetCounts(int pot, int playerCandles, int opponentCandles)
        {
            potText.text = "판돈 " + pot;
            candleText.text = "내 촛불 " + playerCandles + " · 상대 촛불 " + opponentCandles;
        }

        public void ShowAction(string text)
        {
            actionText.text = text ?? string.Empty;
        }

        public void ShowResult(string text)
        {
            resultText.text = text ?? string.Empty;
        }

        public void Clear()
        {
            opponentText.text = string.Empty;
            handInfoText.text = string.Empty;
            potText.text = string.Empty;
            candleText.text = string.Empty;
            actionText.text = string.Empty;
            resultText.text = string.Empty;
        }
    }
}
