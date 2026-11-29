using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using LastGamble.Core;
using LastGamble.Data;
using LastGamble.Presentation;
using LastGamble.UI;
using UnityEngine;

namespace LastGamble.Game
{
    /// <summary>
    /// 상대 한 명과의 승부를 테이블 위에서 진행한다 (CLAUDE.md 4장).
    /// 순서 정하기 → [참가비 → 배분 → 베팅 → 공용 카드 → 베팅 → 쇼다운 → 촛불 이동] 반복 → 승부 종료.
    /// 규칙 판단은 전부 Core(MatchState/HandState)가 하고, 여기서는 그 결과를 연출한다.
    /// </summary>
    public sealed class MatchController : MonoBehaviour
    {
        [SerializeField] private TableView table;
        [SerializeField] private HUD hud;
        [SerializeField] private SubtitleUI subtitle;
        [SerializeField] private OpponentView opponentView;
        [SerializeField] private DealerView dealer;
        [SerializeField] private TextAsset dealerLines;
        [SerializeField] private AudioDirector audioDirector;
        [Tooltip("연출 대기 시간 배율 (작을수록 빠르다). 플레이테스트에서 너무 빠르다는 의견으로 1 → 1.6")]
        [SerializeField] private float pace = 1.6f;

        private StoryText _lines;
        private OpponentId _opponent;
        private IRandom _random;

        public IBetDecider PlayerDecider { get; set; }

        public IBetDecider OpponentDecider { get; set; }

        /// <summary>아이템 지급 확률·보유 한도 (null이면 기획서 기본값).</summary>
        public ItemConfig ItemConfig { get; set; }

        /// <summary>아이템을 쓸 때마다 (사운드·테스트·밸런스 기록용).</summary>
        public event Action<ItemUse> ItemUsed;

        /// <summary>진행 중(또는 마지막) 승부.</summary>
        public MatchState Match { get; private set; }

        public TableView Table => table;

        /// <summary>연출 대기 시간 배율.</summary>
        public float Pace
        {
            get => pace;
            set => pace = Mathf.Max(0.01f, value);
        }

        /// <summary>진행 중인 승부의 상대.</summary>
        public OpponentId Opponent => _opponent;

        public AudioDirector Audio => audioDirector;

        /// <summary>사신 대사: 자막 + 낮게 왜곡된 짧은 소리 (음성 연기 없음, CLAUDE.md 6-5).</summary>
        public IEnumerator SayDealer(string line, float hold)
        {
            if (audioDirector != null)
            {
                audioDirector.PlayDealerVoice();
            }

            return subtitle.Say(line, hold);
        }

        private void SayDealerAsync(string line, float hold)
        {
            if (audioDirector != null)
            {
                audioDirector.PlayDealerVoice();
            }

            subtitle.SayAsync(line, hold);
        }

        public bool IsRunning { get; private set; }

        public StoryText Lines => _lines ?? (_lines = StoryText.From(dealerLines));

        /// <summary>연출 단계 알림 (사운드·테스트 캡처용): TurnOrder, TurnOrderShown, HandStart, Dealt, Bet, Community, Showdown, HandEnd.</summary>
        public event Action<string> Step;

        /// <summary>판 하나가 끝나고 촛불 정산 연출까지 마쳤을 때.</summary>
        public event Action<HandState> HandFinished;

        /// <summary>승부 시작 전에 상대와 촛불을 테이블에 올려 둔다.</summary>
        public void PrepareTable(OpponentId opponent)
        {
            _opponent = opponent;
            MatchConfig config = MatchConfig.For(opponent);
            opponentView.Show(opponent);
            dealer.SetVisible(opponent != OpponentId.Reaper);
            table.Layout.UseReaperDeck(opponent == OpponentId.Reaper);
            table.DestroyCards();
            table.SetupCandles(config.PlayerStartingCandles, config.OpponentStartingCandles);
            table.SyncItems(null);
            ApplyAtmosphere(opponent);
            hud.Clear();
            hud.SetOpponent(OpponentInfo.DisplayName(opponent));
            hud.SetCounts(0, config.PlayerStartingCandles, config.OpponentStartingCandles);
        }

        /// <summary>
        /// 승부에서 진 상대가 의자째 어둠 속으로 끌려가 사라진다 (플레이테스트 피드백: 승리 문구·로비 없이 바로 다음으로).
        /// 상대 앞에 남은 아이템도 함께 사라진다.
        /// </summary>
        public IEnumerator TakeDefeatedOpponent()
        {
            hud.SetVisible(false);
            subtitle.HideImmediate();
            yield return Wait(0.5f);
            table.SyncItems(null);
            if (audioDirector != null)
            {
                audioDirector.PlayDrag();
            }

            table.DipLamp(0.5f);
            yield return opponentView.DragAway(2.6f);
            yield return Wait(0.4f);
        }

        /// <summary>다음 상대를 테이블에 올리고 어둠 속에서 다가와 앉게 한다 (조명이 어두운 동안 부른다).</summary>
        public IEnumerator BringOpponent(OpponentId next)
        {
            PrepareTable(next);
            hud.SetVisible(false);
            if (next == OpponentId.Reaper)
            {
                yield break; // 사신은 딜러 자리에서 사라지고, 불이 켜지면 이미 맞은편에 앉아 있다
            }

            if (audioDirector != null)
            {
                audioDirector.PlayDrag(0.45f);
            }

            yield return opponentView.EmergeFromDarkness(1.8f);
        }

        public IEnumerator RunMatch(OpponentId opponent, IRandom random, Action<MatchOutcome> onFinished)
        {
            if (PlayerDecider == null || OpponentDecider == null)
            {
                throw new InvalidOperationException("PlayerDecider와 OpponentDecider를 먼저 정해야 한다.");
            }

            IsRunning = true;
            _random = random;
            PrepareTable(opponent);
            Match = new MatchState(MatchConfig.For(opponent), random, null, ItemConfig);
            hud.SetVisible(true);

            string opening = opponent == OpponentId.Reaper
                ? Lines.GetRandom("reaper_start", "이제 나와 하자.")
                : Lines.GetRandom("match_start", "다음 손님이군.");
            yield return SayDealer(opening, 1.8f * pace);
            if (Match.Config.CommunityAfterSecondBetting)
            {
                // 사신전 특수 규칙은 반칙이 아니라 공개된 규칙으로 안내한다 (CLAUDE.md 11-2)
                yield return SayDealer(Lines.Get("reaper_rule", "내 판에서는 공용 카드를 마지막 베팅이 끝난 뒤에 연다."), 3f * pace);
            }

            if (Match.Config.ItemsEnabled && opponent == OpponentId.Player3)
            {
                yield return SayDealer(Lines.Get("items_intro", "이제부터는 도구도 쓸 수 있다. 판마다 하나씩 받는다."), 2.6f * pace);
            }

            yield return DecideTurnOrder();

            while (!Match.IsOver)
            {
                HandState hand = Match.StartNextHand();
                yield return PlayHand(hand);
                HandFinished?.Invoke(hand);
            }

            IsRunning = false;
            onFinished?.Invoke(Match.Outcome);
        }

        // ------------------------------------------------------------------ 순서 정하기

        private IEnumerator DecideTurnOrder()
        {
            Step?.Invoke("TurnOrder");
            SayDealerAsync(Lines.Get("turn_order", "한 장씩 뽑아라. 낮은 쪽이 먼저다."), 1.6f * pace);
            TurnOrderResult order = Match.DecideTurnOrder();
            for (int i = 0; i < order.Draws.Count; i++)
            {
                TurnOrderDraw draw = order.Draws[i];
                yield return table.ShowTurnOrderDraw(draw);
                Step?.Invoke("TurnOrderShown");
                yield return Wait(0.9f);
                if (draw.NeedsRedraw)
                {
                    bool reaper = draw.PlayerCard.IsReaper;
                    hud.ShowAction(reaper ? "둘 다 사신 카드라 다시 뽑는다" : "같은 숫자라 다시 뽑는다");
                    SayDealerAsync(Lines.GetRandom(reaper ? "redraw_reaper" : "redraw_same", "다시."), 1.2f * pace);
                    yield return Wait(0.7f);
                }
                else if (draw.ReaperHolder.HasValue)
                {
                    // 사신 카드를 뽑은 쪽이 무조건 이긴다 (후를 가져간다)
                    SayDealerAsync(Lines.GetRandom(draw.ReaperHolder.Value == Seat.Player ? "reaper_drawn_player" : "reaper_drawn_opponent", "사신 카드다."), 1.4f * pace);
                }

                if (i < order.Draws.Count - 1)
                {
                    yield return table.CollectCards();
                }
            }

            hud.ShowAction(DescribeTurnOrder(order));
            yield return Wait(1.6f);
            yield return table.CollectCards();
        }

        private static string DescribeTurnOrder(TurnOrderResult order)
        {
            TurnOrderDraw final = order.FinalDraw;
            string mine = final.PlayerCard.IsReaper ? "사신" : final.PlayerCard.Number.ToString();
            string theirs = final.OpponentCard.IsReaper ? "사신" : final.OpponentCard.Number.ToString();
            string result = order.First == Seat.Player ? "첫 판은 내가 선" : "첫 판은 상대가 선 (나는 후)";
            if (final.ReaperHolder.HasValue)
            {
                result = (final.ReaperHolder.Value == Seat.Player ? "사신 카드로 내가 이겼다 · " : "상대가 사신 카드로 이겼다 · ") + result;
            }

            return "나 " + mine + " · 상대 " + theirs + " → " + result;
        }

        // ------------------------------------------------------------------ 한 판

        private IEnumerator PlayHand(HandState hand)
        {
            Step?.Invoke("HandStart");
            hud.SetHandInfo(Match.HandsStarted, hand.First);
            hud.ShowResult(string.Empty);
            hud.ShowAction(string.Empty);

            hand.Advance(); // 참가비
            yield return table.MoveAntes(HandState.AnteAmount);
            UpdateCounts();

            // 아이템 지급 (플레이어 3부터, 매 판 1개씩, 칸 3개 — 꽉 차면 바꾸거나 받지 않는다. 승부가 끝나면 사라진다)
            if (Match.LastGrants.Count > 0)
            {
                var gives = new List<IEnumerator>();
                var full = new List<ItemGrant>();
                var text = new StringBuilder("아이템 · ");
                foreach (ItemGrant grant in Match.LastGrants)
                {
                    text.Append(grant.Seat == Seat.Player ? "나: " : "상대: ").Append(grant.Item.ToKoreanName());
                    if (grant.Kept)
                    {
                        gives.Add(table.GiveItem(grant.Seat, grant.Item, true));
                        text.Append("   ");
                    }
                    else
                    {
                        full.Add(grant);
                        text.Append(" (칸이 꽉 참)   ");
                    }
                }

                hud.ShowAction(text.ToString().TrimEnd());
                yield return Tween.All(table, gives);
                foreach (ItemGrant grant in full)
                {
                    yield return ResolveFullInventory(grant);
                }

                Step?.Invoke("ItemsGiven");
            }

            hand.Advance(); // 배분 (선 → 후 → 선 → 후)
            var dealtPerSeat = new int[2];
            foreach (DealtCard dealt in hand.DealOrder)
            {
                int index = dealtPerSeat[(int)dealt.Seat]++;
                yield return table.DealHoleCard(dealt.Seat, index, dealt.Card, dealt.Seat == Seat.Player);
            }

            Step?.Invoke("Dealt");

            while (!hand.IsComplete)
            {
                if (hand.IsBetting)
                {
                    yield return BettingTurn(hand);
                }
                else if (hand.Phase == HandPhase.RevealCommunity)
                {
                    hand.Advance();
                    yield return table.RevealCommunity(hand.Community);
                    hud.ShowAction("공용 카드: " + hand.Community.DisplayName);
                    Step?.Invoke("Community");
                    yield return Wait(0.6f);
                }
                else
                {
                    hand.Advance(); // 쇼다운: 판정과 정산은 Core가 한다
                }
            }

            yield return ResolveHand(hand);
        }

        /// <summary>
        /// 아이템 칸이 꽉 찬 채 새 아이템을 받았을 때 (플레이테스트 후 추가): 새 아이템이 자리 옆에 떠 있는 동안
        /// 가진 것 하나와 바꿀지, 받지 않을지 고른다. 가진 것이 모두 새 아이템과 같은 종류면 묻지 않고 받지 않는다.
        /// </summary>
        private IEnumerator ResolveFullInventory(ItemGrant grant)
        {
            Seat seat = grant.Seat;
            string who = seat == Seat.Player ? "나" : "상대";
            ItemView pending = null;
            yield return table.PresentPendingItem(seat, grant.Item, view => pending = view);

            IReadOnlyList<ItemType> options = Match.Items.GetSwapOptions(seat, grant.Item);
            ItemType? discard = null;
            if (options.Count > 0)
            {
                if (seat == Seat.Opponent)
                {
                    hud.ShowAction("상대의 아이템 칸이 꽉 찼다… 무엇을 버릴지 고르는 중");
                }

                IBetDecider decider = seat == Seat.Player ? PlayerDecider : OpponentDecider;
                var context = new ItemSwapContext(seat, _opponent, new List<ItemType>(Match.Items.Get(seat)), grant.Item, options,
                    Match.Candles.GetOwned(seat), Match.Candles.GetStarting(seat));
                yield return decider.ChooseSwap(context, choice => discard = choice);
            }

            if (discard.HasValue && Match.Items.Replace(seat, discard.Value, grant.Item))
            {
                hud.ShowAction(who + ": " + discard.Value.ToKoreanName() + "을(를) 버리고 " + grant.Item.ToKoreanName() + "을(를) 가졌다");
                ItemSwapped?.Invoke(seat, discard.Value, grant.Item);
                yield return table.SwapItem(seat, pending, discard.Value);
            }
            else
            {
                hud.ShowAction(who + ": " + grant.Item.ToKoreanName() + "은(는) 받지 않았다 (칸이 꽉 찼다)");
                yield return table.DiscardPendingItem(pending);
            }

            yield return Wait(0.3f);
        }

        /// <summary>칸이 꽉 차서 아이템을 바꿨을 때 (자리, 버린 것, 받은 것). 테스트·기록용.</summary>
        public event Action<Seat, ItemType, ItemType> ItemSwapped;

        private IEnumerator BettingTurn(HandState hand)
        {
            BettingRound round = hand.CurrentRound;
            Seat actor = round.CurrentActor;
            IBetDecider decider = actor == Seat.Player ? PlayerDecider : OpponentDecider;
            BetAction? chosenAction = null;

            // 아이템은 "내 베팅 차례에 행동하기 전에" 쓴다. 쓰고 나면 같은 차례에 다시 고른다.
            for (int attempt = 0; attempt < 3 && !chosenAction.HasValue; attempt++)
            {
                if (actor == Seat.Opponent)
                {
                    hud.ShowAction("상대가 생각 중…");
                }

                TurnChoice? choice = null;
                yield return decider.Decide(CreateContext(hand, round, actor), c => choice = c);
                if (!choice.HasValue)
                {
                    break;
                }

                if (!choice.Value.IsItem)
                {
                    chosenAction = choice.Value.Action;
                }
                else if (hand.CanUseItem(actor, choice.Value.Item))
                {
                    ItemUse use = hand.UseItem(actor, choice.Value.Item, _random);
                    yield return PresentItemUse(hand, use);
                }
                else
                {
                    Debug.LogWarning("[MatchController] " + actor + "은(는) 지금 " + choice.Value.Item + "을(를) 쓸 수 없다.");
                }
            }

            BetAction decided = chosenAction ?? BetAction.CheckCall;
            if (!round.IsLegal(decided))
            {
                Debug.LogWarning("[MatchController] " + actor + "의 " + decided + "은(는) 지금 할 수 없어 체크/콜로 바꾼다.");
                decided = round.IsLegal(BetAction.CheckCall) ? BetAction.CheckCall : round.GetLegalActions()[0];
            }

            BetRecord record = hand.Bet(actor, decided);
            hud.ShowAction(Describe(record));
            Step?.Invoke("Bet");
            if (record.Paid > 0)
            {
                yield return table.MoveToPot(actor, record.Paid);
            }

            UpdateCounts();
            yield return Wait(0.35f);
        }

        private IEnumerator ResolveHand(HandState hand)
        {
            HandResult result = hand.Result;
            if (result.Reason == HandEndReason.Showdown)
            {
                yield return table.RevealHoleCards(Seat.Opponent);
                hud.ShowResult(DescribeShowdown(hand));
                Step?.Invoke("Showdown");
                yield return Wait(1.2f);
            }
            else
            {
                hud.ShowResult(result.FoldedBy == Seat.Player
                    ? "포기했다 · 판돈 " + result.Pot + "개를 넘겨준다"
                    : "상대가 포기했다 · 판돈 " + result.Pot + "개를 가져온다");
            }

            if (result.IsSplit)
            {
                yield return table.SplitPot();
            }
            else
            {
                yield return table.AwardPot(result.Winner.Value);
            }

            if (result.BacchusExtra > 0)
            {
                // 박카스: 패자가 판돈에 건 만큼 추가로 잃는다
                Seat winner = result.Winner.Value;
                hud.ShowAction("박카스 · " + (winner == Seat.Player ? "상대가" : "내가") + " 촛불 " + result.BacchusExtra + "개를 더 넘긴다");
                yield return Wait(0.4f);
                yield return table.TransferCandles(winner.Other(), winner, result.BacchusExtra);
            }

            table.SyncWith(hand.Candles);
            UpdateCounts();
            yield return Wait(result.Reason == HandEndReason.Showdown ? 2.2f : 1.4f);
            yield return table.CollectCards();
            hud.ShowResult(string.Empty);
            hud.ShowNote(string.Empty);
            Step?.Invoke("HandEnd");
        }

        private IEnumerator PresentItemUse(HandState hand, ItemUse use)
        {
            bool mine = use.Seat == Seat.Player;
            string who = mine ? "나" : "상대";
            ItemUsed?.Invoke(use);
            Step?.Invoke("ItemUsed");
            switch (use.Item)
            {
                case ItemType.Lighter:
                    hud.ShowAction(who + ": 라이터 — 불을 켜자 촛불 하나가 새로 생겼다");
                    yield return table.UseItem(use.Seat, use.Item);
                    yield return table.AddCandle(use.Seat);
                    break;

                case ItemType.Cigarette:
                    if (mine)
                    {
                        hud.ShowAction("나: 담배 — 짧은 불빛에 상대의 카드 한 장이 비친다");
                        yield return table.UseItem(use.Seat, use.Item);
                        yield return table.PeekHoleCard(Seat.Opponent, use.PeekedIndex, 1.4f * pace);
                        hud.AppendNote("엿본 상대 카드: " + use.PeekedCard.DisplayName);
                    }
                    else
                    {
                        hud.ShowAction("상대가 담배에 불을 붙인다… 내 카드 한 장을 봤다");
                        yield return table.UseItem(use.Seat, use.Item);
                        hud.AppendNote("상대가 내 카드 한 장을 알고 있다");
                    }

                    break;

                default:
                    hud.ShowAction(who + ": 박카스 — 이번 판은 촛불이 2배로 오간다");
                    yield return table.UseItem(use.Seat, use.Item);
                    if (hand.GetUsedItem(use.Seat.Other()) != ItemType.Bacchus)
                    {
                        hud.AppendNote("박카스: 지는 쪽이 건 만큼 더 잃는다");
                    }

                    break;
            }

            UpdateCounts();
            yield return Wait(0.3f);
        }

        // ------------------------------------------------------------------ 도우미

        /// <summary>상대가 바뀔수록 조명이 어둡고 붉어진다 (CLAUDE.md 11-2).</summary>
        private void ApplyAtmosphere(OpponentId opponent)
        {
            if (audioDirector != null)
            {
                audioDirector.SetIntensity((int)opponent);
                audioDirector.SetPlayerCandles(MatchConfig.For(opponent).PlayerStartingCandles);
            }

            switch (opponent)
            {
                case OpponentId.Player2:
                    table.SetAtmosphere(1f, new Color(1f, 0.82f, 0.62f));
                    break;
                case OpponentId.Player3:
                    table.SetAtmosphere(0.9f, new Color(1f, 0.77f, 0.57f));
                    break;
                case OpponentId.Player4:
                    table.SetAtmosphere(0.8f, new Color(1f, 0.72f, 0.54f));
                    break;
                default:
                    table.SetAtmosphere(0.7f, new Color(1f, 0.58f, 0.48f));
                    break;
            }
        }

        private BetDecisionContext CreateContext(HandState hand, BettingRound round, Seat actor)
        {
            IReadOnlyList<ItemType> held = Match.Items != null ? new List<ItemType>(Match.Items.Get(actor)) : null;
            return new BetDecisionContext(
                actor,
                _opponent,
                new List<Card>(hand.GetHoleCards(actor)),
                hand.Community,
                hand.Phase == HandPhase.FirstBetting ? 0 : 1,
                hand.CommunityAfterSecondBetting,
                round.GetLegalActions(),
                round.IsFacingRaise,
                hand.Candles.Pot,
                hand.Candles.Get(actor),
                hand.Candles.Get(actor.Other()),
                held,
                hand.GetUsableItems(actor),
                hand.GetUsedItem(actor).HasValue,
                hand.GetPeekedCard(actor),
                hand.BacchusActive);
        }

        private void UpdateCounts()
        {
            CandleLedger candles = Match.Candles;
            hud.SetCounts(candles.Pot, candles.Get(Seat.Player), candles.Get(Seat.Opponent));
            if (audioDirector != null)
            {
                audioDirector.SetPlayerCandles(candles.GetOwned(Seat.Player));
            }
        }

        private string Describe(BetRecord record)
        {
            string who = record.Actor == Seat.Player ? "나" : "상대";
            switch (record.Move)
            {
                case BetMove.Check:
                    return who + ": 체크";
                case BetMove.Call:
                    return who + ": 콜 (+1)";
                case BetMove.Raise:
                    return who + ": 레이즈 (+1)";
                default:
                    return who + ": 포기";
            }
        }

        private static string DescribeShowdown(HandState hand)
        {
            HandResult result = hand.Result;
            var builder = new StringBuilder();
            builder.Append("내 패: ").AppendLine(DescribeHand(result.PlayerHand.Value, hand.GetHoleCards(Seat.Player), hand.Community));
            builder.Append("상대 패: ").AppendLine(DescribeHand(result.OpponentHand.Value, hand.GetHoleCards(Seat.Opponent), hand.Community));
            if (result.IsSplit)
            {
                builder.Append("무승부 · 판돈을 반씩 나눈다");
            }
            else if (result.Winner == Seat.Player)
            {
                builder.Append("이겼다 · 판돈 ").Append(result.Pot).Append("개를 가져온다");
            }
            else
            {
                builder.Append("졌다 · 판돈 ").Append(result.Pot).Append("개를 넘겨준다");
            }

            return builder.ToString();
        }

        private static string DescribeHand(HandValue value, IReadOnlyList<Card> hole, Card community)
        {
            string text = value.Rank.ToKoreanName() + " (합 " + value.Sum + ")";
            var cards = new[] { hole[0], hole[1], community };
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i].IsReaper)
                {
                    CardFace face = value.Faces[i];
                    text += " · 사신 카드=" + (face.Color == CardColor.White ? "흰 " : "검 ") + face.Number;
                }
            }

            return text;
        }

        private WaitForSeconds Wait(float seconds)
        {
            return new WaitForSeconds(seconds * pace);
        }
    }
}
