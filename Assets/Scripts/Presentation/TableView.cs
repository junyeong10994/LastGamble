using System.Collections;
using System.Collections.Generic;
using LastGamble.Core;
using LastGamble.Data;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 카드와 촛불을 만들고 움직인다. 규칙 판단은 하지 않고, MatchController가 Core 결과대로 호출한다.
    /// 촛불은 실물 토큰이라 자리 ↔ 판돈 사이로만 이동한다 (총합 보존, CandleLedger와 같은 구조).
    /// </summary>
    public sealed class TableView : MonoBehaviour
    {
        [SerializeField] private TableLayout layout;
        [SerializeField] private CardArt cardArt;
        [SerializeField] private Material cardFaceMaterial;
        [SerializeField] private Material cardEdgeMaterial;
        [SerializeField] private Material waxMaterial;
        [SerializeField] private Material flameMaterial;
        [SerializeField] private Light playerGlow;
        [SerializeField] private Light opponentGlow;
        [SerializeField] private Light potGlow;
        [SerializeField] private float glowBase = 0.03f;
        [SerializeField] private float glowPerCandle = 0.05f;
        [SerializeField] private float cardFlightTime = 0.35f;
        [SerializeField] private float flipTime = 0.3f;
        [SerializeField] private float candleMoveTime = 0.45f;

        private readonly Dictionary<int, Material> _faceMaterials = new Dictionary<int, Material>();
        private readonly List<CardView> _cards = new List<CardView>();
        private readonly CardView[,] _hole = new CardView[2, HandState.HoleCardCount];
        private readonly List<CandleView>[] _rows = { new List<CandleView>(), new List<CandleView>() };
        private readonly List<CandleView> _pot = new List<CandleView>();
        private Material _backMaterial;
        private Transform _objects;

        public TableLayout Layout => layout;

        public int GetCandleCount(Seat seat)
        {
            return _rows[(int)seat].Count;
        }

        public int PotCandleCount => _pot.Count;

        private void Awake()
        {
            _objects = new GameObject("TableObjects").transform;
            _objects.SetParent(transform, false);
        }

        // ------------------------------------------------------------------ 카드

        /// <summary>순서 정하기: 양쪽 앞에 한 장씩 놓고 앞면으로 뒤집는다.</summary>
        public IEnumerator ShowTurnOrderDraw(TurnOrderDraw draw)
        {
            CardView player = SpawnCard(draw.PlayerCard);
            CardView opponent = SpawnCard(draw.OpponentCard);
            yield return Tween.All(this,
                FlyTo(player, layout.GetDrawSlot(Seat.Player), false),
                FlyTo(opponent, layout.GetDrawSlot(Seat.Opponent), false));
            yield return Tween.All(this, player.Flip(true, flipTime), opponent.Flip(true, flipTime));
        }

        public IEnumerator DealHoleCard(Seat seat, int index, Card card, bool faceUp)
        {
            CardView view = SpawnCard(card);
            _hole[(int)seat, index] = view;
            yield return FlyTo(view, layout.GetCardSlot(seat, index), faceUp);
        }

        /// <summary>공용 카드를 가운데에 놓고 뒤집는다.</summary>
        public IEnumerator RevealCommunity(Card card)
        {
            CardView view = SpawnCard(card);
            yield return FlyTo(view, layout.Community, false);
            yield return view.Flip(true, flipTime);
        }

        /// <summary>쇼다운: 이 자리의 비공개 카드를 앞면으로 뒤집는다.</summary>
        public IEnumerator RevealHoleCards(Seat seat)
        {
            var flips = new List<IEnumerator>();
            for (int i = 0; i < HandState.HoleCardCount; i++)
            {
                CardView view = _hole[(int)seat, i];
                if (view != null && !view.IsFaceUp())
                {
                    flips.Add(view.Flip(true, flipTime));
                }
            }

            yield return Tween.All(this, flips);
        }

        /// <summary>테이블의 카드를 모두 덱(딜러 손)으로 거둬들인다.</summary>
        public IEnumerator CollectCards()
        {
            var moves = new List<IEnumerator>();
            foreach (CardView view in _cards)
            {
                if (view != null)
                {
                    moves.Add(view.MoveTo(layout.Deck.position, CardView.Orientation(layout.Deck.rotation, false), cardFlightTime, 0.05f));
                }
            }

            yield return Tween.All(this, moves);
            DestroyCards();
        }

        public void DestroyCards()
        {
            foreach (CardView view in _cards)
            {
                if (view != null)
                {
                    Destroy(view.gameObject);
                }
            }

            _cards.Clear();
            System.Array.Clear(_hole, 0, _hole.Length);
        }

        private CardView SpawnCard(Card card)
        {
            CardView view = CardView.Create(_objects, card, GetFaceMaterial(card), GetBackMaterial(), cardEdgeMaterial);
            view.transform.SetPositionAndRotation(layout.Deck.position, CardView.Orientation(layout.Deck.rotation, false));
            _cards.Add(view);
            return view;
        }

        private IEnumerator FlyTo(CardView view, Transform slot, bool faceUp)
        {
            return view.MoveTo(CardView.RestPosition(slot), CardView.Orientation(slot.rotation, faceUp), cardFlightTime, 0.08f);
        }

        private Material GetFaceMaterial(Card card)
        {
            if (!_faceMaterials.TryGetValue(card.Id, out Material material))
            {
                material = CreateCardMaterial(cardArt != null ? cardArt.GetFace(card) : PixelArt.GetRuntimeFace(card), "Face " + card);
                _faceMaterials[card.Id] = material;
            }

            return material;
        }

        private Material GetBackMaterial()
        {
            if (_backMaterial == null)
            {
                _backMaterial = CreateCardMaterial(cardArt != null ? cardArt.Back : PixelArt.GetRuntimeBack(), "Back");
            }

            return _backMaterial;
        }

        private Material CreateCardMaterial(Texture2D texture, string name)
        {
            var material = new Material(cardFaceMaterial) { name = name };
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_EmissionMap", texture);
            return material;
        }

        // ------------------------------------------------------------------ 촛불

        /// <summary>승부 시작: 양쪽 줄에 촛불을 새로 놓는다.</summary>
        public void SetupCandles(int playerCount, int opponentCount)
        {
            DestroyCandles();
            for (int i = 0; i < playerCount; i++)
            {
                _rows[(int)Seat.Player].Add(CandleView.Create(_objects, waxMaterial, flameMaterial));
            }

            for (int i = 0; i < opponentCount; i++)
            {
                _rows[(int)Seat.Opponent].Add(CandleView.Create(_objects, waxMaterial, flameMaterial));
            }

            SnapCandles();
        }

        /// <summary>이 자리의 촛불 count개를 판돈으로 옮긴다.</summary>
        public IEnumerator MoveToPot(Seat seat, int count)
        {
            TakeFromRow(seat, count);
            yield return AnimateCandles();
        }

        /// <summary>참가비: 양쪽이 동시에 amount개씩 판돈으로 옮긴다.</summary>
        public IEnumerator MoveAntes(int amount)
        {
            TakeFromRow(Seat.Player, amount);
            TakeFromRow(Seat.Opponent, amount);
            yield return AnimateCandles();
        }

        private void TakeFromRow(Seat seat, int count)
        {
            List<CandleView> row = _rows[(int)seat];
            for (int i = 0; i < count && row.Count > 0; i++)
            {
                CandleView candle = row[row.Count - 1];
                row.RemoveAt(row.Count - 1);
                _pot.Add(candle);
            }
        }

        /// <summary>판돈의 촛불 전부를 승자에게 옮긴다.</summary>
        public IEnumerator AwardPot(Seat winner)
        {
            _rows[(int)winner].AddRange(_pot);
            _pot.Clear();
            yield return AnimateCandles();
        }

        /// <summary>무승부: 판돈을 반씩 나눈다.</summary>
        public IEnumerator SplitPot()
        {
            for (int i = 0; i < _pot.Count; i++)
            {
                _rows[i % 2 == 0 ? (int)Seat.Player : (int)Seat.Opponent].Add(_pot[i]);
            }

            _pot.Clear();
            yield return AnimateCandles();
        }

        /// <summary>장부와 개수가 다르면 바로잡는다 (연출과 규칙이 어긋나지 않게 하는 안전장치).</summary>
        public void SyncWith(CandleLedger ledger)
        {
            bool changed = Resize(_rows[(int)Seat.Player], ledger.Get(Seat.Player));
            changed |= Resize(_rows[(int)Seat.Opponent], ledger.Get(Seat.Opponent));
            changed |= Resize(_pot, ledger.Pot);
            if (changed)
            {
                Debug.LogError("[TableView] 촛불 개수가 장부(CandleLedger)와 달라 바로잡았다. 연출 버그.");
                SnapCandles();
            }
        }

        public void DestroyCandles()
        {
            foreach (List<CandleView> row in _rows)
            {
                DestroyAll(row);
            }

            DestroyAll(_pot);
            UpdateGlow();
        }

        private bool Resize(List<CandleView> list, int target)
        {
            bool changed = false;
            while (list.Count < target)
            {
                list.Add(CandleView.Create(_objects, waxMaterial, flameMaterial));
                changed = true;
            }

            while (list.Count > target)
            {
                Destroy(list[list.Count - 1].gameObject);
                list.RemoveAt(list.Count - 1);
                changed = true;
            }

            return changed;
        }

        private IEnumerator AnimateCandles()
        {
            var moves = new List<IEnumerator>();
            ForEachCandleTarget((candle, position) => moves.Add(Tween.Move(candle.transform, position, Quaternion.identity, candleMoveTime, 0.05f)));
            UpdateGlow();
            yield return Tween.All(this, moves);
        }

        private void SnapCandles()
        {
            ForEachCandleTarget((candle, position) => candle.transform.SetPositionAndRotation(position, Quaternion.identity));
            UpdateGlow();
        }

        private void ForEachCandleTarget(System.Action<CandleView, Vector3> action)
        {
            foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
            {
                List<CandleView> row = _rows[(int)seat];
                for (int i = 0; i < row.Count; i++)
                {
                    action(row[i], layout.GetCandlePosition(seat, i, row.Count));
                }
            }

            for (int i = 0; i < _pot.Count; i++)
            {
                action(_pot[i], layout.GetPotPosition(i, _pot.Count));
            }
        }

        /// <summary>촛불이 적을수록 그 자리 주변이 어두워진다 (CLAUDE.md 6-2).</summary>
        private void UpdateGlow()
        {
            SetGlow(playerGlow, _rows[(int)Seat.Player].Count);
            SetGlow(opponentGlow, _rows[(int)Seat.Opponent].Count);
            SetGlow(potGlow, _pot.Count);
        }

        private void SetGlow(Light light, int count)
        {
            if (light != null)
            {
                light.intensity = count > 0 ? glowBase + glowPerCandle * count : 0f;
            }
        }

        private static void DestroyAll(List<CandleView> list)
        {
            foreach (CandleView candle in list)
            {
                if (candle != null)
                {
                    Destroy(candle.gameObject);
                }
            }

            list.Clear();
        }
    }
}
