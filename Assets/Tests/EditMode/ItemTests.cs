using System;
using System.Collections.Generic;
using LastGamble.AI;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    /// <summary>아이템 규칙 (CLAUDE.md 4-8)과 AI 아이템 사용 (5-3).</summary>
    public class ItemTests
    {
        private const Seat P = Seat.Player;
        private const Seat O = Seat.Opponent;

        /// <summary>선=주인공, 덱은 주인공 W3 W4 / 상대 B1 B8 / 공용 W5 (주인공이 촛불 행렬로 이긴다).</summary>
        private static HandState PlayerWinsHand(CandleLedger candles, ItemInventory items)
        {
            var deck = Deck.FromTopDown(new[] { Card.White(3), Card.Black(1), Card.White(4), Card.Black(8), Card.White(5) });
            var hand = new HandState(P, candles, deck, false, items);
            hand.Advance();
            hand.Advance();
            return hand;
        }

        private static ItemInventory With(Seat seat, params ItemType[] held)
        {
            var items = new ItemInventory();
            foreach (ItemType item in held)
            {
                items.TryAdd(seat, item);
            }

            return items;
        }

        private static void PlayToEnd(HandState hand)
        {
            while (!hand.IsComplete)
            {
                if (hand.IsBetting)
                {
                    hand.Bet(hand.CurrentRound.CurrentActor, BetAction.CheckCall);
                }
                else
                {
                    hand.Advance();
                }
            }
        }

        // ---------------------------------------------------------------- 지급

        [Test]
        public void Config_DefaultChances_MatchDesign()
        {
            ItemConfig config = ItemConfig.Default;

            Assert.That(config.CigaretteChance, Is.EqualTo(0.4).Within(1e-9));
            Assert.That(config.BacchusChance, Is.EqualTo(0.3).Within(1e-9));
            Assert.That(config.LighterChance, Is.EqualTo(0.3).Within(1e-9));
            Assert.That(config.MaxHeld, Is.EqualTo(3), "플레이테스트 후 아이템 칸 3개");
        }

        [Test]
        public void Config_Roll_FollowsChances()
        {
            var counts = new Dictionary<ItemType, int> { [ItemType.Cigarette] = 0, [ItemType.Bacchus] = 0, [ItemType.Lighter] = 0 };
            var random = new GameRandom(1);
            const int trials = 20000;
            for (int i = 0; i < trials; i++)
            {
                counts[ItemConfig.Default.Roll(random)]++;
            }

            Assert.That(counts[ItemType.Cigarette] / (double)trials, Is.EqualTo(0.4).Within(0.015));
            Assert.That(counts[ItemType.Bacchus] / (double)trials, Is.EqualTo(0.3).Within(0.015));
            Assert.That(counts[ItemType.Lighter] / (double)trials, Is.EqualTo(0.3).Within(0.015));
        }

        [Test]
        public void Inventory_Default_HoldsThree_FourthIsNotKept()
        {
            var items = new ItemInventory();

            Assert.That(items.TryAdd(P, ItemType.Cigarette), Is.True);
            Assert.That(items.TryAdd(P, ItemType.Cigarette), Is.True);
            Assert.That(items.IsFull(P), Is.False);
            Assert.That(items.TryAdd(P, ItemType.Bacchus), Is.True);
            Assert.That(items.IsFull(P), Is.True);
            Assert.That(items.TryAdd(P, ItemType.Lighter), Is.False, "칸이 꽉 차면 바로 넣지 않는다 (바꾸기·받지 않기를 고른다)");
            Assert.That(items.Get(P), Is.EqualTo(new[] { ItemType.Cigarette, ItemType.Cigarette, ItemType.Bacchus }));
            Assert.That(items.Count(P, ItemType.Cigarette), Is.EqualTo(2));
        }

        [Test]
        public void Inventory_SwapOptions_DistinctAndExcludeIncoming()
        {
            var items = With(P, ItemType.Cigarette, ItemType.Bacchus, ItemType.Cigarette);

            Assert.That(items.GetSwapOptions(P, ItemType.Lighter), Is.EqualTo(new[] { ItemType.Cigarette, ItemType.Bacchus }));
            Assert.That(items.GetSwapOptions(P, ItemType.Cigarette), Is.EqualTo(new[] { ItemType.Bacchus }), "같은 종류와 바꾸는 것은 의미가 없다");
            Assert.That(With(P, ItemType.Lighter, ItemType.Lighter, ItemType.Lighter).GetSwapOptions(P, ItemType.Lighter), Is.Empty);
        }

        [Test]
        public void Inventory_Replace_SwapsOneHeldItem()
        {
            var items = With(P, ItemType.Cigarette, ItemType.Bacchus, ItemType.Cigarette);

            Assert.That(items.Replace(P, ItemType.Cigarette, ItemType.Lighter), Is.True);
            Assert.That(items.Get(P), Is.EqualTo(new[] { ItemType.Lighter, ItemType.Bacchus, ItemType.Cigarette }));
            Assert.That(items.Replace(P, ItemType.Lighter, ItemType.Lighter), Is.True);
            Assert.That(items.Replace(O, ItemType.Bacchus, ItemType.Lighter), Is.False, "가지고 있지 않으면 바꿀 수 없다");
            Assert.That(items.Get(P).Count, Is.EqualTo(3));
        }

        [Test]
        public void Inventory_WithLimit_DiscardsOverflow()
        {
            // 한도는 ItemConfig.asset에서 다시 켤 수 있다 (0 = 제한 없음)
            var items = new ItemInventory(2);

            Assert.That(items.TryAdd(P, ItemType.Cigarette), Is.True);
            Assert.That(items.TryAdd(P, ItemType.Cigarette), Is.True);
            Assert.That(items.TryAdd(P, ItemType.Bacchus), Is.False);
            Assert.That(items.Get(P), Is.EqualTo(new[] { ItemType.Cigarette, ItemType.Cigarette }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ItemInventory(-1));
        }

        [Test]
        public void Inventory_IsNewEveryMatch()
        {
            // 다음 상대로 넘어가거나 다시 도전하면 MatchState를 새로 만들므로 아이템이 사라진다
            var first = new MatchState(MatchConfig.For(OpponentId.Player3), new GameRandom(3));
            first.DecideTurnOrder();
            first.StartNextHand();
            var next = new MatchState(MatchConfig.For(OpponentId.Player4), new GameRandom(3));

            Assert.That(first.Items.Get(P).Count, Is.EqualTo(1));
            Assert.That(next.Items.Get(P), Is.Empty);
        }

        [Test]
        public void Player2Match_HasNoItems()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(1));
            match.DecideTurnOrder();
            HandState hand = match.StartNextHand();

            Assert.That(match.Items, Is.Null);
            Assert.That(match.LastGrants, Is.Empty);
            Assert.That(hand.ItemsEnabled, Is.False);
        }

        [TestCase(OpponentId.Player3)]
        [TestCase(OpponentId.Player4)]
        [TestCase(OpponentId.Reaper)]
        public void FromPlayer3_EachHandBothGetOneItem_UpToThreeSlots(OpponentId opponent)
        {
            var match = new MatchState(MatchConfig.For(opponent), new GameRandom(2));
            match.DecideTurnOrder();
            for (int handNumber = 1; handNumber <= 4; handNumber++)
            {
                HandState hand = match.StartNextHand();
                Assert.That(match.LastGrants.Count, Is.EqualTo(2));
                Assert.That(match.LastGrants[0].Kept, Is.EqualTo(handNumber <= 3));
                Assert.That(match.LastGrants[1].Kept, Is.EqualTo(handNumber <= 3));
                Assert.That(match.Items.Get(P).Count, Is.EqualTo(Math.Min(handNumber, 3)));
                Assert.That(match.Items.Get(O).Count, Is.EqualTo(Math.Min(handNumber, 3)));
                hand.Advance();
                hand.Advance();
                hand.Bet(hand.First, BetAction.Fold);
            }
        }

        // ---------------------------------------------------------------- 사용 조건

        [Test]
        public void Item_OnlyOnOwnTurn_DuringBetting_OncePerHand()
        {
            var candles = new CandleLedger(5, 5);
            var deck = Deck.FromTopDown(new[] { Card.White(3), Card.Black(1), Card.White(4), Card.Black(8), Card.White(5) });
            var hand = new HandState(P, candles, deck, false, With(P, ItemType.Cigarette, ItemType.Bacchus));

            Assert.That(hand.CanUseItem(P, ItemType.Cigarette), Is.False, "참가비 전(베팅 전)에는 쓸 수 없다");
            hand.Advance();
            hand.Advance();
            Assert.That(hand.CanUseItem(P, ItemType.Cigarette), Is.True);
            Assert.That(hand.CanUseItem(O, ItemType.Cigarette), Is.False, "가지고 있지 않다");

            hand.UseItem(P, ItemType.Cigarette, new GameRandom(1));

            Assert.That(hand.CanUseItem(P, ItemType.Bacchus), Is.False, "한 판에 1개만");
            Assert.That(hand.GetUsedItem(P), Is.EqualTo(ItemType.Cigarette));
            Assert.Throws<InvalidOperationException>(() => hand.UseItem(P, ItemType.Bacchus, new GameRandom(1)));

            hand.Bet(P, BetAction.CheckCall);
            Assert.That(hand.CanUseItem(P, ItemType.Bacchus), Is.False, "상대 차례에는 쓸 수 없다");
        }

        [Test]
        public void ItemsDisabled_CannotUse()
        {
            var hand = PlayerWinsHand(new CandleLedger(5, 5), null);

            Assert.That(hand.CanUseItem(P, ItemType.Bacchus), Is.False);
            Assert.That(hand.GetUsableItems(P), Is.Empty);
        }

        // ---------------------------------------------------------------- 라이터

        [Test]
        public void Lighter_FullCandles_CannotUse()
        {
            // 목숨 5개 그대로면 쓸 수 없다. 참가비로 1개를 걸어 앞에 4개만 보여도 판돈에 건 것까지 내 목숨이다
            var candles = new CandleLedger(5, 5);
            HandState hand = PlayerWinsHand(candles, With(P, ItemType.Lighter));

            Assert.That(candles.Get(P), Is.EqualTo(4));
            Assert.That(candles.GetOwned(P), Is.EqualTo(5));
            Assert.That(hand.CanUseItem(P, ItemType.Lighter), Is.False);
            Assert.That(hand.GetUsableItems(P), Is.Empty);
        }

        [Test]
        public void Lighter_AfterLosingCandles_AddsOne()
        {
            var candles = new CandleLedger(5, 5);
            candles.Bet(P, 2);
            candles.AwardPot(O); // 주인공이 2개를 잃었다 → 3개
            HandState hand = PlayerWinsHand(candles, With(P, ItemType.Lighter, ItemType.Lighter));

            hand.UseItem(P, ItemType.Lighter, null);

            Assert.That(candles.Get(P), Is.EqualTo(3)); // 3 - 참가비 1 + 라이터 1
            Assert.That(candles.GetOwned(P), Is.EqualTo(4));
            Assert.That(hand.CanUseItem(P, ItemType.Lighter), Is.False, "한 판에 아이템은 1개만");
        }

        [Test]
        public void Lighter_CannotExceedStartingCount()
        {
            var candles = new CandleLedger(5, 7);
            candles.Bet(P, 1);
            candles.AwardPot(O); // 주인공 4개, 상대 8개 (판에서 이겨 처음보다 많아질 수는 있다)

            Assert.That(candles.CanAddCandle(P), Is.True);
            candles.AddCandle(P); // 5개
            Assert.That(candles.CanAddCandle(P), Is.False);
            Assert.Throws<InvalidOperationException>(() => candles.AddCandle(P));
            Assert.That(candles.CanAddCandle(O), Is.False, "상대는 자기 처음 개수(사신 7개)가 기준");
        }

        // ---------------------------------------------------------------- 칸이 꽉 찼을 때 AI의 바꾸기

        [Test]
        public void AI_Swap_NewKind_ReplacesDuplicate()
        {
            var held = new[] { ItemType.Cigarette, ItemType.Cigarette, ItemType.Bacchus };
            ItemType? discard = AIBrain.ChooseSwap(held, new[] { ItemType.Cigarette, ItemType.Bacchus }, ItemType.Lighter, 5, 5);

            Assert.That(discard, Is.EqualTo(ItemType.Cigarette), "여러 종류를 고루 갖도록 겹친 것을 버린다");
        }

        [Test]
        public void AI_Swap_IncomingLighter_ReplacesMostDuplicated()
        {
            var held = new[] { ItemType.Cigarette, ItemType.Bacchus, ItemType.Bacchus };

            Assert.That(AIBrain.ChooseSwap(held, new[] { ItemType.Cigarette, ItemType.Bacchus }, ItemType.Lighter, 3, 5), Is.EqualTo(ItemType.Bacchus), "겹친 박카스부터");
        }

        [Test]
        public void AI_Swap_TwoSlots_HurtTakesLighter()
        {
            // 칸을 2개로 줄인 설정에서는 겹침 없이 꽉 찰 수 있다: 다쳤으면 담배를 버리고 라이터를 받는다
            var held = new[] { ItemType.Cigarette, ItemType.Bacchus };

            Assert.That(AIBrain.ChooseSwap(held, held, ItemType.Lighter, 3, 5), Is.EqualTo(ItemType.Cigarette));
            Assert.That(AIBrain.ChooseSwap(held, held, ItemType.Lighter, 5, 5), Is.Null, "다치지 않았으면 받지 않는다");
        }

        [Test]
        public void AI_Swap_OtherwiseSkips()
        {
            var diverse = new[] { ItemType.Lighter, ItemType.Cigarette, ItemType.Bacchus };

            Assert.That(AIBrain.ChooseSwap(diverse, new[] { ItemType.Lighter, ItemType.Bacchus }, ItemType.Cigarette, 5, 5), Is.Null, "이미 종류별로 하나씩 있다");
            Assert.That(AIBrain.ChooseSwap(diverse, System.Array.Empty<ItemType>(), ItemType.Cigarette, 5, 5), Is.Null);
        }

        [Test]
        public void Simulator_MatchesEnd_WithLighterCapAndThreeSlots()
        {
            // 플레이테스트 반영 1차(라이터 상한·칸 제한 없음)에서는 AI끼리 승부가 끝나지 않았다 (사신 촛불 220개)
            foreach (OpponentId opponent in new[] { OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper })
            {
                SimulationSummary summary = MatchSimulator.RunMany("cap", MatchConfig.For(opponent), new AIPersonality(0.35, 0.6, 0.1), AIPersonality.Default(opponent), 20, 31, 60);

                Assert.That(summary.Matches, Is.EqualTo(20));
                Assert.That(summary.AverageHands, Is.LessThan(40), opponent + " 평균 판 수");
            }
        }

        // ---------------------------------------------------------------- 담배

        [Test]
        public void Cigarette_PeeksOneOfOpponentsHoleCards()
        {
            var seen = new HashSet<Card>();
            for (int seed = 0; seed < 40; seed++)
            {
                HandState hand = PlayerWinsHand(new CandleLedger(5, 5), With(P, ItemType.Cigarette));
                ItemUse use = hand.UseItem(P, ItemType.Cigarette, new GameRandom(seed));

                Assert.That(hand.GetHoleCards(O), Does.Contain(use.PeekedCard));
                Assert.That(hand.GetHoleCards(O)[use.PeekedIndex], Is.EqualTo(use.PeekedCard));
                Assert.That(hand.GetPeekedCard(P), Is.EqualTo(use.PeekedCard));
                Assert.That(hand.GetPeekedCard(O), Is.Null);
                seen.Add(use.PeekedCard);
            }

            Assert.That(seen.Count, Is.EqualTo(2), "두 장 중 무작위 1장");
        }

        // ---------------------------------------------------------------- 박카스

        [Test]
        public void Bacchus_Showdown_LoserLosesCommittedAgain()
        {
            var candles = new CandleLedger(5, 5);
            HandState hand = PlayerWinsHand(candles, With(P, ItemType.Bacchus));
            hand.UseItem(P, ItemType.Bacchus, null);
            hand.Bet(P, BetAction.Raise);
            hand.Bet(O, BetAction.CheckCall);   // 판돈 4 (각 2)
            PlayToEnd(hand);

            Assert.That(hand.Result.Winner, Is.EqualTo(P));
            Assert.That(hand.Result.BacchusExtra, Is.EqualTo(2));
            Assert.That(candles.Get(P), Is.EqualTo(9)); // 3 + 판돈 4 + 추가 2
            Assert.That(candles.Get(O), Is.EqualTo(1)); // 3 - 추가 2
            Assert.That(candles.Total, Is.EqualTo(10));
        }

        [Test]
        public void Bacchus_LoserWithoutEnough_LosesEverything()
        {
            var candles = new CandleLedger(5, 2);
            HandState hand = PlayerWinsHand(candles, With(O, ItemType.Bacchus));
            hand.Bet(P, BetAction.Raise);
            hand.UseItem(O, ItemType.Bacchus, null);
            hand.Bet(O, BetAction.CheckCall);   // 상대 0개 남음, 판돈 4
            PlayToEnd(hand);

            Assert.That(hand.Result.Winner, Is.EqualTo(P));
            Assert.That(hand.Result.BacchusExtra, Is.EqualTo(0), "남은 촛불이 없으면 추가로 잃을 것도 없다");
            Assert.That(candles.Get(O), Is.EqualTo(0));
        }

        [Test]
        public void Bacchus_Fold_FolderLosesCommittedAgain()
        {
            var candles = new CandleLedger(5, 5);
            HandState hand = PlayerWinsHand(candles, With(P, ItemType.Bacchus));
            hand.UseItem(P, ItemType.Bacchus, null);
            hand.Bet(P, BetAction.Raise);
            hand.Bet(O, BetAction.Fold);        // 상대가 건 것: 참가비 1

            Assert.That(hand.Result.BacchusExtra, Is.EqualTo(1));
            Assert.That(candles.Get(P), Is.EqualTo(7)); // 3 + 판돈 3 + 추가 1
            Assert.That(candles.Get(O), Is.EqualTo(3)); // 4 - 추가 1
        }

        [Test]
        public void Bacchus_Split_NoExtra()
        {
            var candles = new CandleLedger(5, 5);
            var deck = Deck.FromTopDown(new[] { Card.White(2), Card.Black(2), Card.Black(3), Card.White(3), Card.White(4) });
            var hand = new HandState(P, candles, deck, false, With(P, ItemType.Bacchus));
            hand.Advance();
            hand.Advance();
            hand.UseItem(P, ItemType.Bacchus, null);
            PlayToEnd(hand);

            Assert.That(hand.Result.IsSplit, Is.True);
            Assert.That(hand.Result.BacchusExtra, Is.EqualTo(0));
            Assert.That(candles.Get(P), Is.EqualTo(5));
            Assert.That(candles.Get(O), Is.EqualTo(5));
        }

        [Test]
        public void Bacchus_BothUse_StillOnlyDouble()
        {
            var candles = new CandleLedger(5, 5);
            var items = With(P, ItemType.Bacchus);
            items.TryAdd(O, ItemType.Bacchus);
            HandState hand = PlayerWinsHand(candles, items);
            hand.UseItem(P, ItemType.Bacchus, null);
            hand.Bet(P, BetAction.CheckCall);
            hand.UseItem(O, ItemType.Bacchus, null);
            hand.Bet(O, BetAction.CheckCall);
            PlayToEnd(hand);

            Assert.That(hand.Result.BacchusExtra, Is.EqualTo(1)); // 패자가 건 참가비 1만큼 한 번만
            Assert.That(candles.Get(P), Is.EqualTo(7));
            Assert.That(candles.Get(O), Is.EqualTo(3));
        }

        // ---------------------------------------------------------------- AI 아이템 사용 (5-3)

        private static readonly ItemType[] All = { ItemType.Lighter, ItemType.Cigarette, ItemType.Bacchus };

        [Test]
        public void AI_Lighter_FirstWhenTwoOrFewerCandles()
        {
            AIPersonality personality = AIPersonality.Default(OpponentId.Player4);

            Assert.That(AIBrain.ChooseItem(All, 2, 0.5, personality, new GameRandom(1)), Is.EqualTo(ItemType.Lighter));
            Assert.That(AIBrain.ChooseItem(All, 2, 0.9, personality, new GameRandom(1)), Is.EqualTo(ItemType.Lighter));
        }

        [Test]
        public void AI_Lighter_OtherwiseAfterCigaretteAndBacchus()
        {
            AIPersonality personality = AIPersonality.Default(OpponentId.Player4);

            Assert.That(AIBrain.ChooseItem(All, 5, 0.5, personality, new GameRandom(1)), Is.EqualTo(ItemType.Cigarette), "애매한 승률이면 담배가 먼저");
            Assert.That(AIBrain.ChooseItem(All, 5, 0.8, personality, new GameRandom(1)), Is.EqualTo(ItemType.Bacchus), "강한 패면 박카스가 먼저");
            Assert.That(AIBrain.ChooseItem(All, 5, 0.65, personality, new GameRandom(1)), Is.EqualTo(ItemType.Lighter), "다른 아이템을 안 쓰면 라이터 (손해가 없다)");
            Assert.That(AIBrain.ChooseItem(new[] { ItemType.Lighter }, 9, 0.1, personality, new GameRandom(1)), Is.EqualTo(ItemType.Lighter));
            Assert.That(AIBrain.ChooseItem(new[] { ItemType.Cigarette }, 5, 0.9, personality, new GameRandom(1)), Is.Null);
        }

        [TestCase(0.40, true)]
        [TestCase(0.50, true)]
        [TestCase(0.60, true)]
        [TestCase(0.39, false)]
        [TestCase(0.61, false)]
        public void AI_Cigarette_WhenEquityIsAmbiguous(double equity, bool uses)
        {
            ItemType? item = AIBrain.ChooseItem(new[] { ItemType.Cigarette }, 5, equity, AIPersonality.Default(OpponentId.Player4), new GameRandom(1));

            Assert.That(item.HasValue, Is.EqualTo(uses));
        }

        [Test]
        public void AI_Bacchus_WhenEquityHigh()
        {
            AIPersonality personality = AIPersonality.Default(OpponentId.Player2);

            Assert.That(AIBrain.ChooseItem(new[] { ItemType.Bacchus }, 5, 0.75, personality, new GameRandom(1)), Is.EqualTo(ItemType.Bacchus));
            Assert.That(AIBrain.ChooseItem(new[] { ItemType.Bacchus }, 5, 0.70, personality, new GameRandom(1)), Is.Null);
        }

        [Test]
        public void AI_Player3_UsesBacchusAsBluff_AtBluffRate()
        {
            AIPersonality thug = AIPersonality.Default(OpponentId.Player3);
            AIPersonality businessman = AIPersonality.Default(OpponentId.Player4);
            var random = new GameRandom(5);
            const int trials = 5000;
            int thugUses = 0;
            int businessmanUses = 0;
            for (int i = 0; i < trials; i++)
            {
                if (AIBrain.ChooseItem(new[] { ItemType.Bacchus }, 5, 0.1, thug, random) == ItemType.Bacchus)
                {
                    thugUses++;
                }

                if (AIBrain.ChooseItem(new[] { ItemType.Bacchus }, 5, 0.1, businessman, random) == ItemType.Bacchus)
                {
                    businessmanUses++;
                }
            }

            Assert.That(thugUses / (double)trials, Is.EqualTo(thug.BluffProbability).Within(0.02));
            Assert.That(businessmanUses, Is.EqualTo(0));
        }

        [Test]
        public void RandomMatchesWithItems_CandlesOnlyGrowByLighterUses()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var random = new GameRandom(seed);
                var match = new MatchState(MatchConfig.For(OpponentId.Player3), random);
                int total = match.Candles.Total;
                int lighters = 0;
                match.DecideTurnOrder();
                int guard = 0;
                while (!match.IsOver)
                {
                    Assert.That(++guard, Is.LessThan(5000));
                    HandState hand = match.StartNextHand();
                    while (!hand.IsComplete)
                    {
                        if (hand.IsBetting)
                        {
                            Seat actor = hand.CurrentRound.CurrentActor;
                            IReadOnlyList<ItemType> usable = hand.GetUsableItems(actor);
                            if (usable.Count > 0 && random.NextDouble() < 0.5)
                            {
                                ItemUse use = hand.UseItem(actor, usable[random.Next(usable.Count)], random);
                                if (use.Item == ItemType.Lighter)
                                {
                                    lighters++;
                                }
                            }

                            IReadOnlyList<BetAction> legal = hand.CurrentRound.GetLegalActions();
                            hand.Bet(actor, legal[random.Next(legal.Count)]);
                        }
                        else
                        {
                            hand.Advance();
                        }

                        Assert.That(match.Candles.Total, Is.EqualTo(total + lighters), "seed " + seed);
                    }
                }

                Assert.That(match.Candles.Pot, Is.EqualTo(0));
            }
        }
    }
}
