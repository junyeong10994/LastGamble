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

        private Seat? _hiddenHitSeat;
        private int _hiddenHits;
        private HandResult _hiddenGrant;
        private int _hiddenLoad;
        private Seat? _hiddenLoadSeat;

        public IBetDecider PlayerDecider { get; set; }

        public IBetDecider OpponentDecider { get; set; }

        public ItemConfig ItemConfig { get; set; }

        public RuleConfig Rules { get; set; }

        public event Action<ItemUse> ItemUsed;

        public event Action<ShotResult> ShotFired;

        public MatchState Match { get; private set; }

        public TableView Table => table;

        public float Pace
        {
            get => pace;
            set => pace = Mathf.Max(0.01f, value);
        }

        public OpponentId Opponent => _opponent;

        public AudioDirector Audio => audioDirector;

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

        public event Action<string> Step;

        public event Action<HandState> HandFinished;

        private RuleConfig CurrentRules => Rules ?? RuleConfig.Default;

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

        public IEnumerator TakeDefeatedOpponent(bool enteringReaper)
        {
            hud.SetVisible(false);
            subtitle.HideImmediate();
            if (audioDirector != null && !enteringReaper)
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

        public IEnumerator BringOpponent(OpponentId next)
        {
            PrepareTable(next);
            hud.SetVisible(false);
            if (next == OpponentId.Reaper)
            {
                yield break;
            }

            if (audioDirector != null)
            {
                audioDirector.PlayDrag(0.45f);
            }

            yield return opponentView.EmergeFromDarkness(1.8f);
        }

        public IEnumerator RunMatch(OpponentId opponent, IRandom random, Action<MatchOutcome> onFinished, bool retry = false)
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

            if (!retry)
            {
                string opening = opponent == OpponentId.Reaper
                    ? Lines.GetRandom("reaper_start", "이제 나와 하자.")
                    : Lines.GetRandom("match_start", "다음 손님이군.");
                yield return SayDealer(opening, 1.8f * pace);
                if (opponent == OpponentId.Player2)
                {
                    yield return SayDealer(Lines.Get("rules_intro", "총알을 걸어라. 이긴 쪽이 쏜다."), 2.4f * pace);
                    yield return SayDealer(Lines.Get("items_intro", "도구는 판마다 하나씩 받는다."), 2.2f * pace);
                }

                if (Match.Config.CommunityAfterSecondBetting)
                {
                    yield return SayDealer(Lines.Get("reaper_rule", "내 판에서는 공용 카드를 마지막 베팅이 끝난 뒤에 연다."), 3f * pace);
                }
            }

            yield return DecideTurnOrder(retry);

            int demoHand = 0;
            while (!Match.IsOver)
            {
                HandState hand = Match.StartNextHand();
                ApplyDemoPace(opponent, demoHand++);
                yield return PlayHand(hand);
                HandFinished?.Invoke(hand);
            }

            ApplyDemoPace(opponent, -1);
            IsRunning = false;
            onFinished?.Invoke(Match.Outcome);
        }


        private void ApplyDemoPace(OpponentId opponent, int handIndex)
        {
            float fast = LaunchOptions.DemoFast;
            if (fast <= 0f)
            {
                return;
            }

            int introHands = opponent == OpponentId.Player2 ? 2 : 1;
            bool slow = handIndex < introHands
                || Match.Candles.Get(Seat.Opponent) <= 1
                || Match.Candles.Get(Seat.Player) <= 1;
            float scale = slow ? 1f : fast;
            if (!Mathf.Approximately(Time.timeScale, scale))
            {
                Time.timeScale = scale;
                Debug.Log("[Demo] x" + scale + " " + System.DateTime.Now.ToString("HH:mm:ss.fff"));
            }
        }

        private IEnumerator DecideTurnOrder(bool quiet)
        {
            Step?.Invoke("TurnOrder");
            if (!quiet)
            {
                SayDealerAsync(Lines.Get("turn_order", "한 장씩 뽑아라. 낮은 쪽이 먼저다."), 1.6f * pace);
            }
            audioDirector?.PlayShuffle();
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
                    SayDealerAsync(Lines.GetRandom(reaper ? "redraw_reaper" : "redraw_same", "다시."), 1.2f * pace);
                    yield return Wait(0.7f);
                }
                else if (draw.ReaperHolder.HasValue)
                {
                    SayDealerAsync(Lines.GetRandom(draw.ReaperHolder.Value == Seat.Player ? "reaper_drawn_player" : "reaper_drawn_opponent", "사신 카드다."), 1.4f * pace);
                }

                if (i < order.Draws.Count - 1)
                {
                    yield return table.CollectCards();
                }
            }

            yield return Wait(1.6f);
            yield return table.CollectCards();
        }

        private IEnumerator PlayHand(HandState hand)
        {
            Step?.Invoke("HandStart");
            ClearHidden();
            hud.SetHandInfo(Match.HandsStarted, hand.First);
            hud.ShowResult(string.Empty);
            hud.ShowPlayerHand(null);
            UpdateCounts();

            if (Match.LastGrants.Count > 0)
            {
                var gives = new List<IEnumerator>();
                var full = new List<ItemGrant>();
                foreach (ItemGrant grant in Match.LastGrants)
                {
                    if (grant.Kept)
                    {
                        gives.Add(table.GiveItem(grant.Seat, grant.Item, true));
                    }
                    else
                    {
                        full.Add(grant);
                    }
                }

                yield return Tween.All(table, gives);
                foreach (ItemGrant grant in full)
                {
                    yield return ResolveFullInventory(grant);
                }

                Step?.Invoke("ItemsGiven");
            }

            audioDirector?.PlayShuffle();
            hand.Advance();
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
                    IReadOnlyList<Card> hole = hand.GetHoleCards(Seat.Player);
                    hud.ShowPlayerHand(HandEvaluator.Evaluate(hole[0], hole[1], hand.Community));
                    Step?.Invoke("Community");
                    yield return Wait(0.6f);
                }
                else
                {
                    hand.Advance();
                }
            }

            yield return ResolveBets(hand);
            if (hand.IsAwaitingShot)
            {
                yield return FiringPhase(hand);
            }

            yield return FinishHand(hand);
        }

        private IEnumerator ResolveFullInventory(ItemGrant grant)
        {
            Seat seat = grant.Seat;
            ItemView pending = null;
            yield return table.PresentPendingItem(seat, grant.Item, view => pending = view);

            IReadOnlyList<ItemType> options = Match.Items.GetSwapOptions(seat, grant.Item);
            ItemType? discard = null;
            if (options.Count > 0)
            {
                IBetDecider decider = seat == Seat.Player ? PlayerDecider : OpponentDecider;
                var context = new ItemSwapContext(seat, _opponent, new List<ItemType>(Match.Items.Get(seat)), grant.Item, options,
                    Match.Candles.Get(seat), Match.Candles.GetStarting(seat));
                yield return decider.ChooseSwap(context, choice => discard = choice);
            }

            if (discard.HasValue && Match.Items.Replace(seat, discard.Value, grant.Item))
            {
                ItemSwapped?.Invoke(seat, discard.Value, grant.Item);
                yield return table.SwapItem(seat, pending, discard.Value);
            }
            else
            {
                yield return table.DiscardPendingItem(pending);
            }

            yield return Wait(0.3f);
        }

        public event Action<Seat, ItemType, ItemType> ItemSwapped;

        private IEnumerator BettingTurn(HandState hand)
        {
            BettingRound round = hand.CurrentRound;
            Seat actor = round.CurrentActor;
            IBetDecider decider = actor == Seat.Player ? PlayerDecider : OpponentDecider;
            BetAction? chosenAction = null;

            for (int attempt = 0; attempt < 4 && !chosenAction.HasValue; attempt++)
            {
                if (actor == Seat.Opponent)
                {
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
            Step?.Invoke("Bet");
            if (record.Paid > 0)
            {
                yield return table.BetBullets(actor, record.Paid);
            }

            UpdateCounts();
            yield return Wait(0.35f);
        }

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
                hud.ShowResult(result.FoldedBy == Seat.Player ? "포기했다" : "상대가 포기했다");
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
                _hiddenGrant = result;
            }

            UpdateCounts();
            yield return Wait(0.5f);
        }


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
            Vector3 aimAt = mine ? table.Layout.OpponentHead.position : CameraPosition() + new Vector3(0.2f, -0.05f, 0f);
            ShotChoice? choice = null;
            int load;

            if (foldShot)
            {
                Step?.Invoke("FoldShotChoice");
                yield return decider.ChooseShot(context, c => choice = c);
                if (!choice.HasValue || choice.Value.Declined)
                {
                    hand.DeclineShot();
                    _hiddenGrant = hand.Result;
                    yield return Wait(0.8f);
                    yield break;
                }

                load = Mathf.Clamp(choice.Value.Load, 1, hand.MaxLoad);
                Step?.Invoke("FireStart");
                SayDealerAsync(Lines.GetRandom("fold_shot", "도망쳐도 한 발은 있다."), 1.4f * pace);
                yield return revolver.RaiseAndAim(aimFrom, aimAt, 0.9f, mine ? 1f : 1.6f);
            }
            else
            {
                Step?.Invoke("FireStart");
                SayDealerAsync(Lines.GetRandom(mine ? "fire_player" : "fire_opponent", mine ? "쏴라." : "받아라."), 1.4f * pace);
                yield return revolver.RaiseAndAim(aimFrom, aimAt, 0.9f, mine ? 1f : 1.6f);

                if (!mine)
                {
                }

                yield return decider.ChooseShot(context, c => choice = c);
                load = Mathf.Clamp(choice?.Load ?? 1, 1, hand.MaxLoad);
                if (choice.HasValue && choice.Value.UseStimulant && hand.CanUseItem(shooter, ItemType.Stimulant))
                {
                    ItemUse use = hand.UseItem(shooter, ItemType.Stimulant, _random);
                    yield return PresentItemUse(hand, use);
                }
            }

            int candlesBefore = hand.Candles.Get(target);
            ShotResult shot = hand.Fire(load, _random);
            _hiddenHitSeat = target;
            _hiddenHits = candlesBefore - hand.Candles.Get(target);
            _hiddenGrant = hand.Result;
            _hiddenLoadSeat = shooter;
            _hiddenLoad = load;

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
                yield return Wait(0.55f + (float)_random.NextDouble() * 0.35f);

                if (shot.Pulls[i])
                {
                    if (audioDirector != null)
                    {
                        audioDirector.PlayGunshot();
                    }

                    StartCoroutine(revolver.Fire(true, chamber));
                    _hiddenHits = Mathf.Max(0, _hiddenHits - 1);
                    if (Match.Candles.Get(target) == 0 && _hiddenHits == 0)
                    {
                        ShotFired?.Invoke(shot);
                        Step?.Invoke("Shot");
                        yield return Die(target);
                        yield break;
                    }

                    yield return Hit(target);
                }
                else
                {
                    if (audioDirector != null)
                    {
                        audioDirector.PlayDryFire();
                    }

                    table.DipLamp(0.18f);
                    yield return revolver.Fire(false, chamber);
                    yield return Wait(0.6f);
                }
            }

            ShotFired?.Invoke(shot);
            Step?.Invoke("Shot");
            yield return Wait(0.5f);
            yield return revolver.Lower(0.7f);
        }

        private IEnumerator Hit(Seat target)
        {
            if (target == Seat.Player)
            {
                StartCoroutine(WhiteFlash());
                if (cameraDirector != null)
                {
                    StartCoroutine(cameraDirector.Shake(1.1f, 0.035f));
                }

                if (audioDirector != null)
                {
                    audioDirector.Muffle(3.2f);
                }

                yield return new WaitForSeconds(0.35f);
                yield return table.ExtinguishCandle(Seat.Player);
                UpdateCounts();
                yield return Wait(1.2f);
            }
            else
            {
                audioDirector?.PlayOpponentHit();
                StartCoroutine(table.Flash(table.Layout.OpponentHead.position + Vector3.back * 0.2f, new Color(1f, 0.8f, 0.5f), 3f, 0.35f));
                StartCoroutine(opponentView.Recoil());
                yield return new WaitForSeconds(0.25f);
                yield return table.ExtinguishCandle(Seat.Opponent);
                UpdateCounts();
                yield return Wait(0.8f);
            }
        }

        private IEnumerator Die(Seat loser)
        {
            if (loser == Seat.Player)
            {
                Step?.Invoke("PlayerDown");
                hud.SetVisible(false);
                StartCoroutine(table.ExtinguishCandle(Seat.Player));
                if (audioDirector != null)
                {
                    audioDirector.SetPlayerCandles(0);
                    audioDirector.Muffle(4.5f);
                }

                if (fader != null)
                {
                    fader.SetColor(Color.white);
                    fader.SetAlpha(0.85f);
                }

                if (cameraDirector != null)
                {
                    StartCoroutine(cameraDirector.FallOnTable(0.55f));
                }

                if (fader != null)
                {
                    yield return fader.FadeTo(0f, 0.12f);
                    fader.SetColor(Color.black);
                    yield return new WaitForSeconds(0.5f);
                    yield return fader.FadeTo(1f, 0.9f);
                }
                else
                {
                    yield return new WaitForSeconds(1.5f);
                }

                yield return new WaitForSeconds(0.4f);
            }
            else
            {
                Step?.Invoke("OpponentDown");
                audioDirector?.PlayOpponentHit();
                StartCoroutine(table.Flash(table.Layout.OpponentHead.position + Vector3.back * 0.2f, new Color(1f, 0.8f, 0.5f), 3f, 0.35f));
                StartCoroutine(table.ExtinguishCandle(Seat.Opponent));
                yield return opponentView.Slump();
                UpdateCounts();
                StartCoroutine(table.Revolver.Lower(0.6f));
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

        private IEnumerator FinishHand(HandState hand)
        {
            HandResult result = hand.Result;
            if (!Match.IsOver)
            {
                int playerGrant = result.GetGranted(Seat.Player);
                int opponentGrant = result.GetGranted(Seat.Opponent);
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
            hud.ShowPlayerHand(null);
            Step?.Invoke("HandEnd");
        }

        private IEnumerator PresentItemUse(HandState hand, ItemUse use)
        {
            bool mine = use.Seat == Seat.Player;
            ItemUsed?.Invoke(use);
            Step?.Invoke("ItemUsed");
            switch (use.Item)
            {
                case ItemType.Lighter:
                    yield return table.UseItem(use.Seat, use.Item);
                    yield return table.RelightCandle(use.Seat);
                    break;

                case ItemType.Cigarette:
                    if (mine)
                    {
                        yield return table.UseItem(use.Seat, use.Item);
                        yield return table.PeekHoleCard(Seat.Opponent, use.PeekedIndex, 1.4f * pace);
                        hud.AppendNote("엿본 상대 카드: " + use.PeekedCard.DisplayName);
                    }
                    else
                    {
                        yield return table.UseItem(use.Seat, use.Item);
                        hud.AppendNote("상대가 내 카드 한 장을 알고 있다");
                    }

                    break;

                default:
                    yield return table.UseItem(use.Seat, use.Item);
                    break;
            }

            UpdateCounts();
            yield return Wait(0.3f);
        }


        private void ApplyAtmosphere(OpponentId opponent)
        {
            audioDirector?.PrepareMatch(opponent, MatchConfig.For(opponent, CurrentRules).PlayerStartingCandles);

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

        private static string DescribeShowdown(HandState hand)
        {
            HandResult result = hand.Result;
            if (result.IsSplit)
            {
                return "무승부";
            }

            return result.Winner == Seat.Player ? "이겼다" : "졌다";
        }

        private WaitForSeconds Wait(float seconds)
        {
            return new WaitForSeconds(seconds * pace);
        }
    }
}
