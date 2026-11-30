using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.Game
{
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

        public Seat Seat { get; }

        public OpponentId Opponent { get; }

        public IReadOnlyList<Card> HoleCards { get; }

        public Card Community { get; }

        public int BettingRoundIndex { get; }

        public bool CommunityRevealedLast { get; }

        public IReadOnlyList<BetAction> LegalActions { get; }

        public bool FacingRaise { get; }

        public int PotBullets { get; }

        public int MyCandles { get; }

        public int OtherCandles { get; }

        public int MyBullets { get; }

        public int OtherBullets { get; }

        public int ToCall { get; }

        public int RaiseCost { get; }

        public int RaisesLeft { get; }

        public IReadOnlyList<ItemType> HeldItems { get; }

        public IReadOnlyList<ItemType> UsableItems { get; }

        public IReadOnlyList<ItemType> UsedItems { get; }

        public Card PeekedCard { get; }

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

        public bool IsFoldShot { get; }

        public Seat Shooter { get; }

        public OpponentId Opponent { get; }

        public int Bullets { get; }

        public int MaxLoad { get; }

        public bool CanUseStimulant { get; }

        public int TargetCandles { get; }

        public int MyCandles { get; }
    }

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

        public IReadOnlyList<ItemType> Held { get; }

        public ItemType Incoming { get; }

        public IReadOnlyList<ItemType> Options { get; }

        public int Candles { get; }

        public int StartingCandles { get; }
    }

    public interface IBetDecider
    {
        IEnumerator Decide(BetDecisionContext context, Action<TurnChoice> onDecided);

        IEnumerator ChooseSwap(ItemSwapContext context, Action<ItemType?> onChosen);

        IEnumerator ChooseShot(ShotContext context, Action<ShotChoice> onChosen);
    }
}
