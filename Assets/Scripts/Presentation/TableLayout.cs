using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 배치 지점 모음 (카드 자리, 촛불 줄, 판돈, 덱, 아이템). 씬 빌더가 만들고 연결한다.
    /// 지점(Transform)을 옮기면 카드·촛불이 놓이는 위치가 바뀐다.
    /// 촛불·아이템은 기준점에서 그 자리의 오른쪽(right)으로 줄을 짓고, 줄이 차면 자기 쪽(-forward)으로 다음 줄을 쌓는다.
    /// </summary>
    public sealed class TableLayout : MonoBehaviour
    {
        [SerializeField] private Transform deck;
        [Tooltip("사신전: 사신이 맞은편에 앉으므로 덱이 테이블 위 이 자리에 놓인다")]
        [SerializeField] private Transform reaperDeck;
        [SerializeField] private GameObject reaperDeckVisual;
        [SerializeField] private Transform community;
        [SerializeField] private Transform pot;
        [SerializeField] private Transform[] playerCards = new Transform[HandState.HoleCardCount];
        [SerializeField] private Transform[] opponentCards = new Transform[HandState.HoleCardCount];
        [SerializeField] private Transform playerDraw;
        [SerializeField] private Transform opponentDraw;

        [Header("촛불 (5개씩 줄, 넘치면 다음 줄)")]
        [SerializeField] private Transform playerCandles;
        [SerializeField] private Transform opponentCandles;
        [SerializeField] private float candleSpacing = 0.045f;
        [SerializeField] private float candleRowSpacing = 0.055f;
        [SerializeField] private int candleColumns = 5;

        [Header("판돈")]
        [SerializeField] private float potSpacing = 0.045f;
        [SerializeField] private int potColumns = 4;

        [Header("아이템 (4개씩 줄, 계속 쌓인다)")]
        [SerializeField] private Transform playerItems;
        [SerializeField] private Transform opponentItems;
        [SerializeField] private float itemSpacing = 0.075f;
        [SerializeField] private float itemRowSpacing = 0.07f;
        [SerializeField] private int itemColumns = 4;

        private bool _useReaperDeck;

        /// <summary>카드가 날아오는 덱 위치 (평소에는 딜러의 손, 사신전에서는 테이블 위).</summary>
        public Transform Deck => _useReaperDeck && reaperDeck != null ? reaperDeck : deck;

        public Transform Community => community;

        public Transform Pot => pot;

        /// <summary>사신전이면 덱을 테이블 위(사신 옆)로 옮긴다.</summary>
        public void UseReaperDeck(bool use)
        {
            _useReaperDeck = use;
            if (reaperDeckVisual != null)
            {
                reaperDeckVisual.SetActive(use);
            }
        }

        public Transform GetCardSlot(Seat seat, int index)
        {
            return seat == Seat.Player ? playerCards[index] : opponentCards[index];
        }

        /// <summary>순서 정하기 때 뽑은 카드를 놓는 자리.</summary>
        public Transform GetDrawSlot(Seat seat)
        {
            return seat == Seat.Player ? playerDraw : opponentDraw;
        }

        public Transform GetCandleRow(Seat seat)
        {
            return seat == Seat.Player ? playerCandles : opponentCandles;
        }

        /// <summary>
        /// index번째 촛불 위치. 5개씩 한 줄로 놓고, 넘치면 그 자리 쪽으로 다음 줄을 쌓는다.
        /// 줄 안의 자리는 고정이라 다른 촛불이 빠져도 남은 촛불이 움직이지 않는다. count는 예전 호출과의 호환용.
        /// </summary>
        public Vector3 GetCandlePosition(Seat seat, int index, int count)
        {
            Transform anchor = GetCandleRow(seat);
            int columns = Mathf.Max(1, candleColumns);
            int row = index / columns;
            int column = index % columns;
            float x = (column - (columns - 1) * 0.5f) * candleSpacing;
            return anchor.position + anchor.right * x - anchor.forward * (row * candleRowSpacing);
        }

        /// <summary>판돈 자리에서 index번째 촛불 위치 (격자, 가운데 정렬).</summary>
        public Vector3 GetPotPosition(int index, int count)
        {
            int columns = Mathf.Max(1, potColumns);
            int rows = Mathf.Max(1, (count + columns - 1) / columns);
            int row = index / columns;
            int column = index % columns;
            int inRow = Mathf.Min(columns, count - row * columns);
            float x = (column - (inRow - 1) * 0.5f) * potSpacing;
            float z = (row - (rows - 1) * 0.5f) * potSpacing;
            return pot.position + pot.right * x + pot.forward * z;
        }

        /// <summary>index번째 아이템 위치. 4개씩 줄을 짓고, 넘치면 자기 쪽으로 다음 줄 (보유 한도가 없어 계속 쌓인다).</summary>
        public Vector3 GetItemPosition(Seat seat, int index)
        {
            Transform anchor = seat == Seat.Player ? playerItems : opponentItems;
            if (anchor == null)
            {
                return GetCandleRow(seat).position;
            }

            int columns = Mathf.Max(1, itemColumns);
            int row = index / columns;
            int column = index % columns;
            return anchor.position + anchor.right * (column * itemSpacing) - anchor.forward * (row * itemRowSpacing);
        }
    }
}
