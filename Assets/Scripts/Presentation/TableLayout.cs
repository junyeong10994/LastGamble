using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 배치 지점 모음 (카드 자리, 촛불 줄, 판돈, 덱). 씬 빌더가 만들고 연결한다.
    /// 지점(Transform)을 옮기면 카드·촛불이 놓이는 위치가 바뀐다.
    /// </summary>
    public sealed class TableLayout : MonoBehaviour
    {
        [SerializeField] private Transform deck;
        [SerializeField] private Transform community;
        [SerializeField] private Transform pot;
        [SerializeField] private Transform[] playerCards = new Transform[HandState.HoleCardCount];
        [SerializeField] private Transform[] opponentCards = new Transform[HandState.HoleCardCount];
        [SerializeField] private Transform playerDraw;
        [SerializeField] private Transform opponentDraw;
        [SerializeField] private Transform playerCandles;
        [SerializeField] private Transform opponentCandles;
        [SerializeField] private float candleSpacing = 0.05f;
        [SerializeField] private float potSpacing = 0.045f;
        [SerializeField] private int potColumns = 4;

        /// <summary>딜러가 카드를 쥐고 있는 위치 (카드가 여기서 날아간다).</summary>
        public Transform Deck => deck;

        public Transform Community => community;

        public Transform Pot => pot;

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

        /// <summary>촛불 줄에서 index번째 위치 (count개를 가운데 정렬).</summary>
        public Vector3 GetCandlePosition(Seat seat, int index, int count)
        {
            Transform row = GetCandleRow(seat);
            float offset = (index - (count - 1) * 0.5f) * candleSpacing;
            return row.position + row.right * offset;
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
    }
}
