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
            int potBullets,
            int myCandles,
            int otherCandles,
            int myBullets,
            int otherBullets,
            int toCall,
            int raiseCost,
            int raisesLeft,
            IReadOnlyList<ItemType> heldItems = null,
            IReadOnlyList<ItemType> usableItems = null,
            IReadOnlyList<ItemType> usedItems = null,
            Card peekedCard = null,
            int bulletsAfterFold = RuleConfig.DefaultBulletsAfterFold)
        {
            BulletsAfterFold = bulletsAfterFold;
            Seat = seat;
            Opponent = opponent;
            HoleCards = holeCards;
            Community = community;
            BettingRoundIndex = bettingRoundIndex;
            CommunityRevealedLast = communityRevealedLast;
            LegalActions = legalActions;
            FacingRaise = facingRaise;
            PotBullets = potBullets;
            MyCandles = myCandles;
            OtherCandles = otherCandles;
            MyBullets = myBullets;
            OtherBullets = otherBullets;
            ToCall = toCall;
            RaiseCost = raiseCost;
            RaisesLeft = raisesLeft;
            HeldItems = heldItems ?? NoItems;
            UsableItems = usableItems ?? NoItems;
            UsedItems = usedItems ?? NoItems;
            PeekedCard = peekedCard;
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

        /// <summary>판에 걸린 총알.</summary>
        public int PotBullets { get; }

        public int MyCandles { get; }

        public int OtherCandles { get; }

        /// <summary>내 앞에 남은 총알.</summary>
        public int MyBullets { get; }

        public int OtherBullets { get; }

        /// <summary>콜하려면 더 걸어야 하는 총알.</summary>
        public int ToCall { get; }

        /// <summary>지금 레이즈하면 거는 총알.</summary>
        public int RaiseCost { get; }

        /// <summary>이번 라운드에 남은 레이즈 횟수.</summary>
        public int RaisesLeft { get; }

        /// <summary>가지고 있는 아이템.</summary>
        public IReadOnlyList<ItemType> HeldItems { get; }

        /// <summary>지금 쓸 수 있는 아이템.</summary>
        public IReadOnlyList<ItemType> UsableItems { get; }

        /// <summary>이번 판에 이미 쓴 아이템 종류 (같은 종류는 한 판에 1번).</summary>
        public IReadOnlyList<ItemType> UsedItems { get; }

        /// <summary>담배로 엿본 상대 카드 (없으면 null).</summary>
        public Card PeekedCard { get; }

        /// <summary>포기하면 다음 판에 받는 총알 (규칙 설정값).</summary>
        public int BulletsAfterFold { get; }

        public bool ItemUsedThisHand => UsedItems.Count > 0;

        public bool HasUsed(ItemType item)
        {
            for (int i = 0; i < UsedItems.Count; i++)
            {
                if (UsedItems[i] == item)
                {
                    return true;
                }
            }

            return false;
        }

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

    /// <summary>이겨서 쏠 때 고를 정보 (CLAUDE.md 4-9). 상대가 포기했으면 쏘지 않을 수도 있다 (IsFoldShot).</summary>
    public sealed class ShotContext
    {
        public ShotContext(Seat shooter, OpponentId opponent, int bullets, int maxLoad, bool canUseStimulant, int targetCandles, int myCandles, bool isFoldShot = false)
        {
            Shooter = shooter;
            Opponent = opponent;
            Bullets = bullets;
            MaxLoad = maxLoad;
            CanUseStimulant = canUseStimulant;
            TargetCandles = targetCandles;
            MyCandles = myCandles;
            IsFoldShot = isFoldShot;
        }

        /// <summary>상대가 포기해서 쏠지 말지 고르는 경우 (최대 1발, 각성제 불가, Load 0 = 쏘지 않기).</summary>
        public bool IsFoldShot { get; }

        public Seat Shooter { get; }

        public OpponentId Opponent { get; }

        /// <summary>쏘는 쪽이 가진 총알 (판돈을 가져온 뒤).</summary>
        public int Bullets { get; }

        /// <summary>넣을 수 있는 최대 수 (6발, 총알이 적으면 가진 만큼).</summary>
        public int MaxLoad { get; }

        /// <summary>각성제를 가지고 있어 쓸 수 있는지.</summary>
        public bool CanUseStimulant { get; }

        /// <summary>맞는 쪽의 남은 촛불.</summary>
        public int TargetCandles { get; }

        public int MyCandles { get; }
    }

    /// <summary>장전 선택: 넣을 총알 수와 각성제 사용 여부. 포기한 상대를 쏘지 않으면 Load 0.</summary>
    public readonly struct ShotChoice
    {
        public ShotChoice(int load, bool useStimulant)
        {
            Load = load;
            UseStimulant = useStimulant;
        }

        public int Load { get; }

        public bool UseStimulant { get; }

        public bool Declined => Load <= 0;

        public static ShotChoice Decline => new ShotChoice(0, false);

        public override string ToString()
        {
            return Declined ? "쏘지 않음" : Load + "발" + (UseStimulant ? " + 각성제" : string.Empty);
        }
    }

    /// <summary>아이템 칸이 꽉 찼을 때 새로 받은 아이템을 어떻게 할지 고르는 데 쓰는 정보.</summary>
    public sealed class ItemSwapContext
    {
        public ItemSwapContext(Seat seat, OpponentId opponent, IReadOnlyList<ItemType> held, ItemType incoming, IReadOnlyList<ItemType> options, int candles, int startingCandles)
        {
            Seat = seat;
            Opponent = opponent;
            Held = held;
            Incoming = incoming;
            Options = options;
            Candles = candles;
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

        /// <summary>켜져 있는 촛불 (목숨).</summary>
        public int Candles { get; }

        public int StartingCandles { get; }
    }

    /// <summary>결정 주체 (사람: 버튼, AI: 계산).</summary>
    public interface IBetDecider
    {
        IEnumerator Decide(BetDecisionContext context, Action<TurnChoice> onDecided);

        /// <summary>칸이 꽉 찼을 때: 버릴 가진 아이템을 고르거나(바꾸기), null(받지 않기).</summary>
        IEnumerator ChooseSwap(ItemSwapContext context, Action<ItemType?> onChosen);

        /// <summary>이겼을 때: 몇 발 넣을지, 각성제를 쓸지. 상대가 포기했으면 쏘지 않기(Load 0)도 고를 수 있다.</summary>
        IEnumerator ChooseShot(ShotContext context, Action<ShotChoice> onChosen);
    }
}
