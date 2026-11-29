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
    /// 상대 한 명과의 승부를 테이블 위에서 진행한다 (CLAUDE.md 4장, 총알 룰렛).
    /// 순서 정하기 → [아이템 → 배분 → 베팅 → 공용 카드 → 베팅 → 쇼다운 → 발사 → 총알 지급] 반복 → 승부 종료.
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
        [Tooltip("맞았을 때 흔들림·쓰러짐 연출")]
        [SerializeField] private CameraDirector cameraDirector;
        [Tooltip("맞았을 때 하얗게 번쩍, 쓰러진 뒤 암전")]
        [SerializeField] private ScreenFader fader;
        [Tooltip("연출 대기 시간 배율 (작을수록 빠르다). 플레이테스트에서 너무 빠르다는 의견으로 1 → 1.6")]
        [SerializeField] private float pace = 1.6f;

        private StoryText _lines;
        private OpponentId _opponent;
        private IRandom _random;

        // 발사 결과는 Core가 먼저 정하므로, 연출이 따라잡을 때까지 화면 숫자에는 아직 보이지 않은 부분을 감춘다
        private Seat? _hiddenHitSeat;
        private int _hiddenHits;
        private HandResult _hiddenGrant;
        private int _hiddenLoad;
        private Seat? _hiddenLoadSeat;

        public IBetDecider PlayerDecider { get; set; }

        public IBetDecider OpponentDecider { get; set; }

        /// <summary>아이템 지급 확률·보유 한도 (null이면 기획서 기본값).</summary>
        public ItemConfig ItemConfig { get; set; }

        /// <summary>촛불·총알 수치 (null이면 기획서 기본값).</summary>
        public RuleConfig Rules { get; set; }

        /// <summary>아이템을 쓸 때마다 (사운드·테스트·밸런스 기록용).</summary>
        public event Action<ItemUse> ItemUsed;

        /// <summary>리볼버를 쏠 때마다 (테스트·기록용).</summary>
        public event Action<ShotResult> ShotFired;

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

        /// <summary>
        /// 연출 단계 알림 (사운드·테스트 캡처용): TurnOrder, TurnOrderShown, HandStart, ItemsGiven, Dealt, Bet, ItemUsed, Community,
        /// Showdown, FireStart, Loaded, Shot, PlayerDown, OpponentDown, HandEnd.
        /// </summary>
        public event Action<string> Step;

        /// <summary>판 하나가 끝나고 정산 연출까지 마쳤을 때.</summary>
        public event Action<HandState> HandFinished;

        private RuleConfig CurrentRules => Rules ?? RuleConfig.Default;

        /// <summary>승부 시작 전에 상대와 촛불·총알을 테이블에 올려 둔다.</summary>
        public void PrepareTable(OpponentId opponent)
        {
            _opponent = opponent;
            MatchConfig config = MatchConfig.For(opponent, CurrentRules);
            opponentView.Show(opponent);
            dealer.SetVisible(opponent != OpponentId.Reaper);
            table.Layout.UseReaperDeck(opponent == OpponentId.Reaper);
            table.DestroyCards();
            table.SetupCandles(config.PlayerStartingCandles, config.OpponentStartingCandles);
            table.SetupBullets(config.Rules.StartingBullets, config.Rules.StartingBullets);
            if (table.Revolver != null)
            {
                table.Revolver.SnapToRest();
            }

            table.SyncItems(null);
            ApplyAtmosphere(opponent);
            hud.Clear();
            hud.SetOpponent(OpponentInfo.DisplayName(opponent));
            hud.SetCounts(0, config.PlayerStartingCandles, config.OpponentStartingCandles, config.Rules.StartingBullets, config.Rules.StartingBullets);
            ClearHidden();
        }

        /// <summary>
        /// 승부에서 진 상대가 쓰러진 뒤 → 잠깐 정적 → 의자째 어둠 속으로 빠르게 빨려 들어간다 (CLAUDE.md 6-7).
        /// 상대 앞에 남은 아이템·총알도 함께 사라진다.
        /// </summary>
        public IEnumerator TakeDefeatedOpponent()
        {
            hud.SetVisible(false);
            subtitle.HideImmediate();
            if (audioDirector != null)
            {
                StartCoroutine(audioDirector.Silence(1.1f, 1.6f));
            }

            yield return new WaitForSeconds(1.1f);
            table.SyncItems(null);
            if (audioDirector != null)
            {
                audioDirector.PlayDrag();
            }

            table.DipLamp(0.5f);
            yield return opponentView.DragAway(1.3f);
            yield return Wait(0.3f);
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
            Match = new MatchState(MatchConfig.For(opponent, CurrentRules), random, null, ItemConfig);
            hud.SetVisible(true);

            string opening = opponent == OpponentId.Reaper
                ? Lines.GetRandom("reaper_start", "이제 나와 하자.")
                : Lines.GetRandom("match_start", "다음 손님이군.");
            yield return SayDealer(opening, 1.8f * pace);
            if (opponent == OpponentId.Player2)
            {
                // 첫 승부: 총알 룰렛 규칙과 도구를 짧게 안내한다
                yield return SayDealer(Lines.Get("rules_intro", "총알을 걸어라. 이긴 쪽이 쏜다."), 2.4f * pace);
                yield return SayDealer(Lines.Get("items_intro", "도구는 판마다 하나씩 받는다."), 2.2f * pace);
            }

            if (Match.Config.CommunityAfterSecondBetting)
            {
                // 사신전 특수 규칙은 반칙이 아니라 공개된 규칙으로 안내한다 (CLAUDE.md 11-2)
                yield return SayDealer(Lines.Get("reaper_rule", "내 판에서는 공용 카드를 마지막 베팅이 끝난 뒤에 연다."), 3f * pace);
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
            ClearHidden();
            hud.SetHandInfo(Match.HandsStarted, hand.First);
            hud.ShowResult(string.Empty);
            hud.ShowAction(string.Empty);
            UpdateCounts();

            // 아이템 지급 (매 판 1개씩, 칸 2개 — 꽉 차면 바꾸거나 받지 않는다. 승부가 끝나면 사라진다)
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

            hand.Advance(); // 배분 (선 → 후 → 선 → 후), 참가비 없음
            var dealtPerSeat = new int[2];
            foreach (DealtCard dealt in hand.DealOrder)
            {
                int index = dealtPerSeat[(int)dealt.Seat]++;
                yield return table.DealHoleCard(dealt.Seat, index, dealt.Card, dealt.Seat == Seat.Player);
            }

            Step?.Invoke("Dealt");

            while (!hand.IsComplete && !hand.IsAwaitingShot)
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
                    hand.Advance(); // 쇼다운: 판정과 총알 정산은 Core가 한다
                }
            }

            yield return ResolveBets(hand);
            if (hand.IsAwaitingShot)
            {
                yield return FiringPhase(hand);
            }

            yield return FinishHand(hand);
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
                    Match.Candles.Get(seat), Match.Candles.GetStarting(seat));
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

            // 아이템은 "내 베팅 차례에 행동하기 전에" 쓴다. 종류가 다르면 같은 차례에 여러 개를 쓸 수 있다.
            for (int attempt = 0; attempt < 4 && !chosenAction.HasValue; attempt++)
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
                yield return table.BetBullets(actor, record.Paid);
            }

            UpdateCounts();
            yield return Wait(0.35f);
        }

        /// <summary>포기 또는 쇼다운: 카드를 공개하고 걸린 총알을 승자에게(무승부면 각자에게) 옮긴다.</summary>
        private IEnumerator ResolveBets(HandState hand)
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
                bool canShoot = hand.IsFoldShot;
                hud.ShowResult(result.FoldedBy == Seat.Player
                    ? "포기했다 · 걸린 총알 " + result.Pot + "발을 넘겨준다" + (canShoot ? " · 상대가 1발로 쏠 수 있다" : string.Empty)
                    : "상대가 포기했다 · 걸린 총알 " + result.Pot + "발을 가져온다" + (canShoot ? " · 1발로 쏠 수 있다" : string.Empty));
            }

            if (result.IsSplit)
            {
                yield return table.ReturnPot();
            }
            else
            {
                yield return table.AwardPot(result.Winner.Value);
            }

            if (hand.IsComplete)
            {
                _hiddenGrant = result; // 지급 연출 전까지 화면 숫자에서 뺀다
            }

            UpdateCounts();
            yield return Wait(0.5f);
        }

        // ------------------------------------------------------------------ 발사 (CLAUDE.md 4-9, 6-7)

        private IEnumerator FiringPhase(HandState hand)
        {
            Seat shooter = hand.Shooter.Value;
            Seat target = shooter.Other();
            bool mine = shooter == Seat.Player;
            bool foldShot = hand.IsFoldShot;
            RevolverView revolver = table.Revolver;
            IBetDecider decider = mine ? PlayerDecider : OpponentDecider;
            var context = new ShotContext(shooter, _opponent, hand.Bullets.Get(shooter), hand.MaxLoad, hand.CanUseItem(shooter, ItemType.Stimulant),
                hand.Candles.Get(target), hand.Candles.Get(shooter), foldShot);
            Vector3 aimFrom = mine ? table.Layout.PlayerAim.position : table.Layout.OpponentAim.position;
            // 상대가 쏠 때는 총구가 나를 향하되, 총 옆모습이 보이도록 살짝 비껴 겨누고 크게 보이게 한다
            Vector3 aimAt = mine ? table.Layout.OpponentHead.position : CameraPosition() + new Vector3(0.2f, -0.05f, 0f);
            ShotChoice? choice = null;
            int load;

            if (foldShot)
            {
                // 상대가 포기했다: 이긴 쪽이 최대 1발로 쏠지 먼저 고르고, 쏠 때만 리볼버를 든다 (CLAUDE.md 4-9)
                Step?.Invoke("FoldShotChoice");
                hud.ShowAction(mine ? "상대가 포기했다 · 1발로 쏠 수 있다" : "상대가 리볼버를 내려다본다… 쏠지 고르는 중");
                yield return decider.ChooseShot(context, c => choice = c);
                if (!choice.HasValue || choice.Value.Declined)
                {
                    hand.DeclineShot();
                    _hiddenGrant = hand.Result;
                    hud.ShowAction(mine ? "쏘지 않았다 · 총알을 아꼈다" : "상대는 쏘지 않았다");
                    yield return Wait(0.8f);
                    yield break;
                }

                load = Mathf.Clamp(choice.Value.Load, 1, hand.MaxLoad);
                Step?.Invoke("FireStart");
                hud.ShowAction(mine ? "포기한 상대에게 리볼버를 든다" : "포기했는데도… 상대가 리볼버를 든다");
                SayDealerAsync(Lines.GetRandom("fold_shot", "도망쳐도 한 발은 있다."), 1.4f * pace);
                yield return revolver.RaiseAndAim(aimFrom, aimAt, 0.9f, mine ? 1f : 1.6f);
            }
            else
            {
                // 1. 리볼버를 든다: 내가 쏘면 화면 아래에서 상대 얼굴을, 상대가 쏘면 상대 쪽에서 나를 겨눈다
                Step?.Invoke("FireStart");
                hud.ShowAction(mine ? "리볼버를 들었다" : "상대 쪽에서 리볼버가 들려 나를 겨눈다…");
                SayDealerAsync(Lines.GetRandom(mine ? "fire_player" : "fire_opponent", mine ? "쏴라." : "받아라."), 1.4f * pace);
                yield return revolver.RaiseAndAim(aimFrom, aimAt, 0.9f, mine ? 1f : 1.6f);

                // 2. 장전 수와 각성제를 고른다
                if (!mine)
                {
                    hud.ShowAction("상대가 몇 발 넣을지 고르는 중…");
                }

                yield return decider.ChooseShot(context, c => choice = c);
                load = Mathf.Clamp(choice?.Load ?? 1, 1, hand.MaxLoad);
                if (choice.HasValue && choice.Value.UseStimulant && hand.CanUseItem(shooter, ItemType.Stimulant))
                {
                    ItemUse use = hand.UseItem(shooter, ItemType.Stimulant, _random);
                    yield return PresentItemUse(hand, use);
                }
            }

            // 3. 판정은 Core가 한 번에 한다 (약실 배치·회전·방아쇠). 연출은 그 결과를 따라간다
            int pulls = hand.PullCount;
            int candlesBefore = hand.Candles.Get(target);
            ShotResult shot = hand.Fire(load, _random);
            _hiddenHitSeat = target;
            _hiddenHits = candlesBefore - hand.Candles.Get(target);
            _hiddenGrant = hand.Result;
            _hiddenLoadSeat = shooter;
            _hiddenLoad = load;
            string chance = (Revolver.HitChance(load, pulls) * 100).ToString("0") + "%";
            hud.ShowAction((mine ? "나: " : "상대: ") + load + "발" + (pulls > 1 ? " + 각성제" : string.Empty) + " · 맞을 확률 " + chance);

            yield return table.LoadRevolver(shooter, shot.Chambers);
            _hiddenLoad = 0;
            UpdateCounts();
            Step?.Invoke("Loaded");
            if (audioDirector != null)
            {
                audioDirector.PlayCylinderSpin();
            }

            yield return revolver.Spin(1.1f, shot.StartChamber);
            yield return Wait(0.35f);

            for (int i = 0; i < shot.Pulls.Count; i++)
            {
                int chamber = (shot.StartChamber + i) % Revolver.Chambers;
                if (audioDirector != null)
                {
                    audioDirector.PlayHammer();
                }

                yield return revolver.Cock(0.22f);
                table.DipLamp(0.12f);
                yield return Wait(0.55f + (float)_random.NextDouble() * 0.35f); // 방아쇠 직전의 정적

                if (shot.Pulls[i])
                {
                    if (audioDirector != null)
                    {
                        audioDirector.PlayGunshot();
                    }

                    StartCoroutine(revolver.Fire(true, chamber));
                    _hiddenHits = Mathf.Max(0, _hiddenHits - 1);
                    yield return Hit(target);
                }
                else
                {
                    if (audioDirector != null)
                    {
                        audioDirector.PlayDryFire();
                    }

                    hud.ShowAction("딸깍 — 빈 약실이었다");
                    table.DipLamp(0.18f);
                    yield return revolver.Fire(false, chamber);
                    yield return Wait(0.6f);
                }
            }

            ShotFired?.Invoke(shot);
            Step?.Invoke("Shot");
            yield return Wait(0.5f);
            yield return revolver.Lower(0.7f);

            if (hand.Candles.Get(target) == 0)
            {
                yield return Defeat(target);
            }
        }

        /// <summary>맞았다: 내가 맞으면 하얗게 번쩍 → 깜빡임·흔들림 → 먹먹한 소리 → 회복. 상대가 맞으면 뒤로 젖혀진다. 촛불 하나가 꺼진다.</summary>
        private IEnumerator Hit(Seat target)
        {
            bool fatal = Match.Candles.Get(target) == 0 && _hiddenHits == 0;
            if (target == Seat.Player)
            {
                hud.ShowAction("맞았다 — 내 촛불 하나가 꺼졌다");
                StartCoroutine(WhiteFlash());
                if (cameraDirector != null && !fatal)
                {
                    StartCoroutine(cameraDirector.Shake(1.1f, 0.035f));
                }

                if (audioDirector != null)
                {
                    audioDirector.Muffle(fatal ? 4.5f : 3.2f);
                }

                yield return new WaitForSeconds(0.35f);
                yield return table.ExtinguishCandle(Seat.Player);
                UpdateCounts();
                yield return Wait(fatal ? 0.4f : 1.2f);
            }
            else
            {
                hud.ShowAction("맞혔다 — 상대 촛불 하나가 꺼졌다");
                StartCoroutine(table.Flash(table.Layout.OpponentHead.position + Vector3.back * 0.2f, new Color(1f, 0.8f, 0.5f), 3f, 0.35f));
                if (!fatal)
                {
                    StartCoroutine(opponentView.Recoil());
                }

                yield return new WaitForSeconds(0.25f);
                yield return table.ExtinguishCandle(Seat.Opponent);
                UpdateCounts();
                yield return Wait(0.8f);
            }
        }

        /// <summary>마지막 촛불이 꺼졌다. 내가 지면 테이블 위로 쓰러지고 암전, 상대가 지면 앞으로 쓰러진다.</summary>
        private IEnumerator Defeat(Seat loser)
        {
            if (loser == Seat.Player)
            {
                Step?.Invoke("PlayerDown");
                hud.SetVisible(false);
                if (cameraDirector != null)
                {
                    yield return cameraDirector.FallOnTable(1.6f);
                }

                if (fader != null)
                {
                    fader.SetColor(Color.black);
                    yield return fader.FadeTo(1f, 1.2f);
                }

                yield return new WaitForSeconds(0.6f);
            }
            else
            {
                Step?.Invoke("OpponentDown");
                yield return opponentView.Slump();
                yield return Wait(0.6f);
            }
        }

        private IEnumerator WhiteFlash()
        {
            if (fader == null)
            {
                yield break;
            }

            fader.SetColor(Color.white);
            fader.SetAlpha(1f);
            yield return new WaitForSeconds(0.1f);
            const float duration = 1.5f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                float flicker = Mathf.Sin(elapsed * 43f) > 0.25f ? 1f : 0.45f;
                fader.SetAlpha((1f - k) * (1f - k) * flicker);
                yield return null;
            }

            fader.SetAlpha(0f);
            fader.SetColor(Color.black);
        }

        private Vector3 CameraPosition()
        {
            if (cameraDirector != null)
            {
                return cameraDirector.transform.position;
            }

            Camera main = Camera.main;
            return main != null ? main.transform.position : new Vector3(0f, 1.17f, -0.98f);
        }

        /// <summary>판 종료: 각자 새 총알을 받는다 (포기한 쪽은 적게). 승부가 끝났으면 생략한다.</summary>
        private IEnumerator FinishHand(HandState hand)
        {
            HandResult result = hand.Result;
            if (!Match.IsOver)
            {
                int playerGrant = result.GetGranted(Seat.Player);
                int opponentGrant = result.GetGranted(Seat.Opponent);
                string note = result.FoldedBy.HasValue ? " (포기한 쪽은 " + CurrentRules.BulletsAfterFold + "발)" : string.Empty;
                hud.ShowAction("판이 끝났다 · 총알 지급: 나 +" + playerGrant + "발, 상대 +" + opponentGrant + "발" + note);
                yield return table.GrantBullets(playerGrant, opponentGrant);
                ClearHidden();
                table.SyncBullets(Match.Bullets);
            }

            ClearHidden();
            table.SyncCandles(Match.Candles);
            UpdateCounts();
            yield return Wait(result.Reason == HandEndReason.Showdown ? 1.4f : 1f);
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
                    hud.ShowAction(who + ": 라이터 — 꺼진 촛불에 다시 불을 붙였다");
                    yield return table.UseItem(use.Seat, use.Item);
                    yield return table.RelightCandle(use.Seat);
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
                    hud.ShowAction(who + ": 각성제 — 방아쇠를 한 번 더 당긴다");
                    yield return table.UseItem(use.Seat, use.Item);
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
                audioDirector.SetPlayerCandles(MatchConfig.For(opponent, CurrentRules).PlayerStartingCandles);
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
            var used = new List<ItemType>(3);
            foreach (ItemType item in ItemTypeExtensions.All)
            {
                if (hand.HasUsed(actor, item))
                {
                    used.Add(item);
                }
            }

            return new BetDecisionContext(
                actor,
                _opponent,
                new List<Card>(hand.GetHoleCards(actor)),
                hand.Community,
                hand.Phase == HandPhase.FirstBetting ? 0 : 1,
                hand.CommunityAfterSecondBetting,
                round.GetLegalActions(),
                round.IsFacingRaise,
                hand.Bullets.Pot,
                hand.Candles.Get(actor),
                hand.Candles.Get(actor.Other()),
                hand.Bullets.Get(actor),
                hand.Bullets.Get(actor.Other()),
                round.ToCall,
                round.RaiseCost,
                round.RaisesLeft,
                held,
                hand.GetUsableItems(actor),
                used,
                hand.GetPeekedCard(actor),
                hand.Rules.BulletsAfterFold);
        }

        private void ClearHidden()
        {
            _hiddenHitSeat = null;
            _hiddenHits = 0;
            _hiddenGrant = null;
            _hiddenLoad = 0;
            _hiddenLoadSeat = null;
        }

        /// <summary>화면 숫자: Core 값에서 아직 연출되지 않은 발사·지급을 되돌려 보여 준다.</summary>
        private void UpdateCounts()
        {
            if (Match == null)
            {
                return;
            }

            var candles = new[] { Match.Candles.Get(Seat.Player), Match.Candles.Get(Seat.Opponent) };
            var bullets = new[] { Match.Bullets.Get(Seat.Player), Match.Bullets.Get(Seat.Opponent) };
            if (_hiddenHitSeat.HasValue)
            {
                candles[(int)_hiddenHitSeat.Value] += _hiddenHits;
            }

            if (_hiddenGrant != null)
            {
                bullets[0] -= _hiddenGrant.GetGranted(Seat.Player);
                bullets[1] -= _hiddenGrant.GetGranted(Seat.Opponent);
            }

            if (_hiddenLoadSeat.HasValue)
            {
                bullets[(int)_hiddenLoadSeat.Value] += _hiddenLoad;
            }

            hud.SetCounts(Match.Bullets.Pot, candles[0], candles[1], Mathf.Max(0, bullets[0]), Mathf.Max(0, bullets[1]));
            if (audioDirector != null)
            {
                audioDirector.SetPlayerCandles(candles[0]);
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
                    return who + ": 콜 (총알 " + record.Paid + "발)";
                case BetMove.Raise:
                    return who + ": 레이즈 (총알 " + record.Paid + "발)";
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
                builder.Append("무승부 · 건 총알을 돌려받는다 (발사 없음)");
            }
            else if (result.Winner == Seat.Player)
            {
                builder.Append("이겼다 · 걸린 총알 ").Append(result.Pot).Append("발을 가져오고 쏜다");
            }
            else
            {
                builder.Append("졌다 · 상대가 걸린 총알 ").Append(result.Pot).Append("발을 가져가고 쏜다");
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
