using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.Game
{
    /// <summary>
    /// 베팅 결정에 쓸 수 있는 정보. 행동하는 자리의 카드와 공개된 정보만 담는다.
    /// 상대의 비공개 카드는 들어 있지 않다 (AI 반칙 금지, CLAUDE.md 5-1). 단, 담배로 엿본 1장은 PeekedCard로 들어간다 (5-3).
    /// </summary>
    public sealed class BetDecisionContext
    {
        private static readonly IReadOnlyList<ItemType> NoItems = Array.Empty<ItemType>();

        public BetDecisionContext(
            Seat seat,
            OpponentId opponent,
            IReadOnlyList<Card> holeCards,
            Card community,
            int bettingRoundIndex,
            bool communityRevealedLast,
            IReadOnlyList<BetAction> legalActions,
            bool facingRaise,
            int pot,
            int myCandles,
            int otherCandles,
            IReadOnlyList<ItemType> heldItems = null,
            IReadOnlyList<ItemType> usableItems = null,
            bool itemUsedThisHand = false,
            Card peekedCard = null,
            bool bacchusActive = false)
        {
            Seat = seat;
            Opponent = opponent;
            HoleCards = holeCards;
            Community = community;
            BettingRoundIndex = bettingRoundIndex;
            CommunityRevealedLast = communityRevealedLast;
            LegalActions = legalActions;
            FacingRaise = facingRaise;
            Pot = pot;
            MyCandles = myCandles;
            OtherCandles = otherCandles;
            HeldItems = heldItems ?? NoItems;
            UsableItems = usableItems ?? NoItems;
            ItemUsedThisHand = itemUsedThisHand;
            PeekedCard = peekedCard;
            BacchusActive = bacchusActive;
        }

        /// <summary>행동하는 자리.</summary>
        public Seat Seat { get; }

        /// <summary>이번 승부의 상대 (AI 성향 선택용).</summary>
        public OpponentId Opponent { get; }

        /// <summary>행동하는 자리의 카드 2장.</summary>
        public IReadOnlyList<Card> HoleCards { get; }

        /// <summary>공개된 공용 카드. 아직이면 null.</summary>
        public Card Community { get; }

        /// <summary>0 = 첫 번째 베팅, 1 = 두 번째 베팅.</summary>
        public int BettingRoundIndex { get; }

        /// <summary>사신전 규칙: 공용 카드가 두 번째 베팅 뒤에 공개된다.</summary>
        public bool CommunityRevealedLast { get; }

        public IReadOnlyList<BetAction> LegalActions { get; }

        /// <summary>상대의 레이즈를 받은 상태인지 (체크/콜 = 콜).</summary>
        public bool FacingRaise { get; }

        public int Pot { get; }

        public int MyCandles { get; }

        public int OtherCandles { get; }

        /// <summary>가지고 있는 아이템.</summary>
        public IReadOnlyList<ItemType> HeldItems { get; }

        /// <summary>지금 쓸 수 있는 아이템.</summary>
        public IReadOnlyList<ItemType> UsableItems { get; }

        /// <summary>이번 판에 이미 아이템을 썼는지 (한 판에 1개).</summary>
        public bool ItemUsedThisHand { get; }

        /// <summary>담배로 엿본 상대 카드 (없으면 null).</summary>
        public Card PeekedCard { get; }

        /// <summary>이번 판에 박카스가 걸렸는지.</summary>
        public bool BacchusActive { get; }

        public bool IsLegal(BetAction action)
        {
            for (int i = 0; i < LegalActions.Count; i++)
            {
                if (LegalActions[i] == action)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>차례에 고른 것: 베팅 행동 또는 아이템 사용 (아이템을 쓰면 같은 차례에 다시 고른다).</summary>
    public readonly struct TurnChoice
    {
        private TurnChoice(bool isItem, BetAction action, ItemType item)
        {
            IsItem = isItem;
            Action = action;
            Item = item;
        }

        public bool IsItem { get; }

        public BetAction Action { get; }

        public ItemType Item { get; }

        public static TurnChoice Bet(BetAction action)
        {
            return new TurnChoice(false, action, default);
        }

        public static TurnChoice Use(ItemType item)
        {
            return new TurnChoice(true, default, item);
        }

        public override string ToString()
        {
            return IsItem ? "아이템 " + Item : Action.ToString();
        }
    }

    /// <summary>아이템 칸이 꽉 찼을 때 새로 받은 아이템을 어떻게 할지 고르는 데 쓰는 정보.</summary>
    public sealed class ItemSwapContext
    {
        public ItemSwapContext(Seat seat, OpponentId opponent, IReadOnlyList<ItemType> held, ItemType incoming, IReadOnlyList<ItemType> options, int ownedCandles, int startingCandles)
        {
            Seat = seat;
            Opponent = opponent;
            Held = held;
            Incoming = incoming;
            Options = options;
            OwnedCandles = ownedCandles;
            StartingCandles = startingCandles;
        }

        public Seat Seat { get; }

        public OpponentId Opponent { get; }

        /// <summary>가지고 있는 아이템 (칸이 꽉 찬 상태).</summary>
        public IReadOnlyList<ItemType> Held { get; }

        /// <summary>새로 받은 아이템.</summary>
        public ItemType Incoming { get; }

        /// <summary>바꿀 수 있는 가진 아이템 종류 (새 아이템과 같은 종류는 빠진다).</summary>
        public IReadOnlyList<ItemType> Options { get; }

        /// <summary>목숨 (판돈에 건 것 포함).</summary>
        public int OwnedCandles { get; }

        public int StartingCandles { get; }
    }

    /// <summary>베팅 결정 주체 (사람: 버튼, AI: 계산).</summary>
    public interface IBetDecider
    {
        IEnumerator Decide(BetDecisionContext context, Action<TurnChoice> onDecided);

        /// <summary>칸이 꽉 찼을 때: 버릴 가진 아이템을 고르거나(바꾸기), null(받지 않기).</summary>
        IEnumerator ChooseSwap(ItemSwapContext context, Action<ItemType?> onChosen);
    }
}
