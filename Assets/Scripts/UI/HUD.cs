using LastGamble.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 최소한의 화면 정보: 상대, 판 번호, 선/후, 걸린 총알, 양쪽 촛불·총알, 행동 기록, 판정 결과 (CLAUDE.md 6-4, 11-2).
    /// 주 정보는 테이블 위 촛불·총알로 보여 주므로 글씨는 작게 둔다.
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
        [SerializeField] private Text noteText;

        /// <summary>판이 끝날 때까지 남겨 두는 메모 (엿본 카드 등).</summary>
        public void ShowNote(string text)
        {
            if (noteText != null)
            {
                noteText.text = text ?? string.Empty;
            }
        }

        public void AppendNote(string line)
        {
            if (noteText != null)
            {
                noteText.text = string.IsNullOrEmpty(noteText.text) ? line : noteText.text + "\n" + line;
            }
        }

        public void SetVisible(bool visible)
        {
            if (root != null)
            {
                root.SetActive(visible);
            }
        }

        /// <summary>
        /// 상대 이름은 화면에 쓰지 않는다 (플레이테스트 2차 의견: 좌측 상단 글씨를 지움). 인물은 맞은편 모델로 보여 준다.
        /// </summary>
        public void SetOpponent(string name)
        {
            opponentText.text = string.Empty;
        }

        /// <summary>판 번호만 "3 ROUND"처럼 짧게 (선/후 문구는 지움).</summary>
        public void SetHandInfo(int handNumber, Seat first)
        {
            handInfoText.text = handNumber + " ROUND";
        }

        /// <summary>
        /// 판에 걸린 총알, 양쪽 촛불·총알 수는 글씨로 쓰지 않는다 (플레이테스트 2차 의견: 우측 상단 글씨를 지움).
        /// 테이블 위 촛불·총알 실물이 곧 표시다 (CLAUDE.md 11-2).
        /// </summary>
        public void SetCounts(int potBullets, int playerCandles, int opponentCandles, int playerBullets, int opponentBullets)
        {
            potText.text = string.Empty;
            candleText.text = string.Empty;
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
            ShowNote(string.Empty);
        }
    }
}
