using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.Game
{
    /// <summary>
    /// 베팅 결정에 쓸 수 있는 정보. 행동하는 자리의 카드와 공개된 정보만 담는다.
    /// 상대의 비공개 카드는 들어 있지 않다 (AI 반칙 금지, CLAUDE.md 5-1).
    /// </summary>
    public sealed class BetDecisionContext
    {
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
            int otherCandles)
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

    /// <summary>베팅 결정 주체 (사람: 버튼, AI: 계산).</summary>
    public interface IBetDecider
    {
        IEnumerator Decide(BetDecisionContext context, Action<BetAction> onDecided);
    }
}
