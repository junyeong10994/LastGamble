using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 배치 지점 모음 (카드 자리, 촛불 줄, 총알 줄, 판돈, 덱, 아이템, 리볼버). 씬 빌더가 만들고 연결한다.
    /// 지점(Transform)을 옮기면 카드·촛불·총알이 놓이는 위치가 바뀐다.
    /// 촛불·총알·아이템은 기준점에서 그 자리의 오른쪽(right)으로 줄을 짓고, 줄이 차면 자기 쪽(-forward)으로 다음 줄을 쌓는다.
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

        [Header("촛불 (목숨, 5개씩 줄)")]
        [SerializeField] private Transform playerCandles;
        [SerializeField] private Transform opponentCandles;
        [SerializeField] private float candleSpacing = 0.045f;
        [SerializeField] private float candleRowSpacing = 0.055f;
        [SerializeField] private int candleColumns = 5;

        [Header("총알 (판돈, 세워 둔다)")]
        [SerializeField] private Transform playerBullets;
        [SerializeField] private Transform opponentBullets;
        [SerializeField] private float bulletSpacing = 0.023f;
        [SerializeField] private float bulletRowSpacing = 0.03f;
        [SerializeField] private int bulletColumns = 6;

        [Header("판돈 (걸린 총알을 눕혀 놓는다)")]
        [SerializeField] private float potSpacing = 0.034f;
        [SerializeField] private int potColumns = 5;

        [Header("아이템 (2칸)")]
        [SerializeField] private Transform playerItems;
        [SerializeField] private Transform opponentItems;
        [SerializeField] private float itemSpacing = 0.075f;
        [SerializeField] private float itemRowSpacing = 0.07f;
        [SerializeField] private int itemColumns = 4;

        [Header("리볼버")]
        [Tooltip("평소 리볼버가 눕혀져 있는 자리")]
        [SerializeField] private Transform revolverRest;
        [Tooltip("내가 쏠 때 리볼버를 드는 자리 (카메라 앞)")]
        [SerializeField] private Transform playerAim;
        [Tooltip("상대가 쏠 때 리볼버가 떠 있는 자리 (상대 가슴 앞)")]
        [SerializeField] private Transform opponentAim;
        [Tooltip("상대 얼굴 (내가 겨누는 곳)")]
        [SerializeField] private Transform opponentHead;

        private bool _useReaperDeck;

        /// <summary>카드가 날아오는 덱 위치 (평소에는 딜러의 손, 사신전에서는 테이블 위).</summary>
        public Transform Deck => _useReaperDeck && reaperDeck != null ? reaperDeck : deck;

        public Transform Community => community;

        public Transform Pot => pot;

        public Transform RevolverRest => revolverRest;

        public Transform PlayerAim => playerAim;

        public Transform OpponentAim => opponentAim;

        public Transform OpponentHead => opponentHead;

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
        /// 촛불은 꺼져도 자리에 남으므로 위치가 바뀌지 않는다.
        /// </summary>
        public Vector3 GetCandlePosition(Seat seat, int index)
        {
            Transform anchor = GetCandleRow(seat);
            int columns = Mathf.Max(1, candleColumns);
            int row = index / columns;
            int column = index % columns;
            float x = (column - (columns - 1) * 0.5f) * candleSpacing;
            return anchor.position + anchor.right * x - anchor.forward * (row * candleRowSpacing);
        }

        /// <summary>index번째 총알 위치 (세운 자세). 6발씩 줄, 넘치면 자기 쪽으로 다음 줄.</summary>
        public Vector3 GetBulletPosition(Seat seat, int index)
        {
            Transform anchor = seat == Seat.Player ? playerBullets : opponentBullets;
            if (anchor == null)
            {
                return GetCandleRow(seat).position;
            }

            int columns = Mathf.Max(1, bulletColumns);
            int row = index / columns;
            int column = index % columns;
            return anchor.position + anchor.right * (column * bulletSpacing) - anchor.forward * (row * bulletRowSpacing);
        }

        /// <summary>판돈 자리에서 index번째 총알 위치 (눕힌 자세, 격자 가운데 정렬).</summary>
        public Vector3 GetPotPosition(int index, int count)
        {
            int columns = Mathf.Max(1, potColumns);
            int rows = Mathf.Max(1, (count + columns - 1) / columns);
            int row = index / columns;
            int column = index % columns;
            int inRow = Mathf.Min(columns, count - row * columns);
            float x = (column - (inRow - 1) * 0.5f) * potSpacing * 0.5f;
            float z = (row - (rows - 1) * 0.5f) * potSpacing - BulletView.Height * 0.5f;
            return pot.position + pot.right * x + pot.forward * z + Vector3.up * 0.0055f;
        }

        /// <summary>index번째 아이템 위치. 4개씩 줄을 짓고, 넘치면 자기 쪽으로 다음 줄.</summary>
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
