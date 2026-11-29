using System;
using System.Collections.Generic;
using LastGamble.AI;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    /// <summary>아이템 (CLAUDE.md 4-8, 총알 룰렛): 담배 30% / 각성제 50% / 라이터 20%, 칸 2개, 종류별로 한 판에 1번.</summary>
    public class ItemTests
    {
        private const Seat P = Seat.Player;
        private const Seat O = Seat.Opponent;

        /// <summary>주인공 W3·W4 + 공용 W5 = 촛불 행렬, 상대 B1·B8 → 주인공 승리 (선 = 주인공).</summary>
        private static HandState NewHand(ItemInventory items, int candles = 4, int bullets = 6)
        {
            var ledger = new CandleLedger(candles, candles);
            return new HandState(P, ledger, new BulletLedger(bullets, bullets),
                Deck.FromTopDown(new[] { Card.White(3), Card.Black(1), Card.White(4), Card.Black(8), Card.White(5) }), false, items, RuleConfig.Default);
        }

        private static ItemInventory Give(Seat seat, params ItemType[] items)
        {
            var inventory = new ItemInventory(0);
            foreach (ItemType item in items)
            {
                inventory.TryAdd(seat, item);
            }

            return inventory;
        }

        private static void ToShowdown(HandState hand)
        {
            if (hand.Phase == HandPhase.Deal)
            {
                hand.Advance();
            }

            while (!hand.IsComplete && !hand.IsAwaitingShot)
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

        // ------------------------------------------------------------------ 설정·보유

        [Test]
        public void Config_DefaultChances_MatchDesign()
        {
            ItemConfig config = ItemConfig.Default;

            Assert.That(config.CigaretteChance, Is.EqualTo(0.3).Within(1e-9));
            Assert.That(config.StimulantChance, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(config.LighterChance, Is.EqualTo(0.2).Within(1e-9));
            Assert.That(config.MaxHeld, Is.EqualTo(3));
        }

        [Test]
        public void Config_Roll_FollowsChances()
        {
            var random = new GameRandom(9);
            var counts = new int[3];
            const int rolls = 20000;
            for (int i = 0; i < rolls; i++)
            {
                counts[(int)ItemConfig.Default.Roll(random)]++;
            }

            Assert.That(counts[(int)ItemType.Cigarette] / (double)rolls, Is.EqualTo(0.3).Within(0.015));
            Assert.That(counts[(int)ItemType.Stimulant] / (double)rolls, Is.EqualTo(0.5).Within(0.015));
            Assert.That(counts[(int)ItemType.Lighter] / (double)rolls, Is.EqualTo(0.2).Within(0.015));
        }

        [Test]
        public void Inventory_Default_HoldsThree_FourthIsNotKept()
        {
            var inventory = new ItemInventory();

            Assert.That(inventory.TryAdd(P, ItemType.Cigarette), Is.True);
            Assert.That(inventory.TryAdd(P, ItemType.Stimulant), Is.True);
            Assert.That(inventory.TryAdd(P, ItemType.Stimulant), Is.True);
            Assert.That(inventory.IsFull(P), Is.True);
            Assert.That(inventory.TryAdd(P, ItemType.Lighter), Is.False);
            Assert.That(inventory.Get(P), Is.EqualTo(new[] { ItemType.Cigarette, ItemType.Stimulant, ItemType.Stimulant }));
        }

        [Test]
        public void Inventory_SwapOptions_DistinctAndExcludeIncoming()
        {
            var inventory = new ItemInventory();
            inventory.TryAdd(P, ItemType.Stimulant);
            inventory.TryAdd(P, ItemType.Cigarette);

            Assert.That(inventory.GetSwapOptions(P, ItemType.Stimulant), Is.EqualTo(new[] { ItemType.Cigarette }));
            Assert.That(inventory.GetSwapOptions(P, ItemType.Lighter), Is.EqualTo(new[] { ItemType.Cigarette, ItemType.Stimulant }));
        }

        [Test]
        public void Inventory_Replace_SwapsOneHeldItem()
        {
            var inventory = new ItemInventory();
            inventory.TryAdd(P, ItemType.Stimulant);
            inventory.TryAdd(P, ItemType.Stimulant);

            Assert.That(inventory.Replace(P, ItemType.Stimulant, ItemType.Lighter), Is.True);
            Assert.That(inventory.Count(P, ItemType.Stimulant), Is.EqualTo(1));
            Assert.That(inventory.Count(P, ItemType.Lighter), Is.EqualTo(1));
            Assert.That(inventory.Replace(P, ItemType.Cigarette, ItemType.Lighter), Is.False);
        }

        [Test]
        public void EveryMatch_FromPlayer2_EachHandBothGetOneItem_UpToThreeSlots()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(4));
            match.DecideTurnOrder();

            for (int hand = 1; hand <= 5; hand++)
            {
                HandState state = match.StartNextHand();
                Assert.That(match.LastGrants.Count, Is.EqualTo(2));
                Assert.That(match.Items.Get(P).Count, Is.EqualTo(Math.Min(hand, 3)));
                Assert.That(match.Items.Get(O).Count, Is.EqualTo(Math.Min(hand, 3)));
                foreach (ItemGrant grant in match.LastGrants)
                {
                    Assert.That(grant.Kept, Is.EqualTo(hand <= 3));
                }

                state.Advance();
                state.Bet(state.First, BetAction.Fold);
                state.DeclineShot();
            }
        }

        [Test]
        public void Inventory_IsNewEveryMatch()
        {
            var first = new MatchState(MatchConfig.For(OpponentId.Player3), new GameRandom(1));
            first.DecideTurnOrder();
            first.StartNextHand();
            var retry = new MatchState(MatchConfig.For(OpponentId.Player3), new GameRandom(1));

            Assert.That(first.Items.Get(P).Count, Is.EqualTo(1));
            Assert.That(retry.Items.Get(P).Count, Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ 쓰는 때

        [Test]
        public void BettingItems_OnlyOnOwnTurn_DuringBetting()
        {
            ItemInventory items = Give(P, ItemType.Cigarette);
            items.TryAdd(O, ItemType.Cigarette);
            HandState hand = NewHand(items);

            Assert.That(hand.CanUseItem(P, ItemType.Cigarette), Is.False, "배분 전");
            hand.Advance();
            Assert.That(hand.CanUseItem(P, ItemType.Cigarette), Is.True);
            Assert.That(hand.CanUseItem(O, ItemType.Cigarette), Is.False, "상대 차례가 아니다");
        }

        [Test]
        public void SameKind_OncePerHand_EvenWhenHoldingTwo()
        {
            HandState hand = NewHand(Give(P, ItemType.Cigarette, ItemType.Cigarette));
            hand.Advance();

            hand.UseItem(P, ItemType.Cigarette, new GameRandom(1));

            Assert.That(hand.HasUsed(P, ItemType.Cigarette), Is.True);
            Assert.That(hand.CanUseItem(P, ItemType.Cigarette), Is.False, "같은 종류는 한 판에 1번");
            hand.Bet(P, BetAction.CheckCall);
            hand.Bet(O, BetAction.CheckCall);
            hand.Advance();
            Assert.That(hand.CanUseItem(P, ItemType.Cigarette), Is.False, "두 번째 베팅에서도 안 된다");
        }

        [Test]
        public void DifferentKinds_CanBeUsedInSameTurn()
        {
            HandState hand = NewHand(Give(P, ItemType.Cigarette, ItemType.Lighter));
            hand.Candles.Extinguish(P);
            hand.Advance();

            hand.UseItem(P, ItemType.Cigarette, new GameRandom(1));
            Assert.That(hand.CanUseItem(P, ItemType.Lighter), Is.True, "다른 종류는 같은 차례에 함께 쓸 수 있다");
            hand.UseItem(P, ItemType.Lighter, null);

            Assert.That(hand.Candles.Get(P), Is.EqualTo(4));
        }

        [Test]
        public void ItemsDisabled_CannotUse()
        {
            HandState hand = NewHand(null);
            hand.Advance();

            Assert.That(hand.ItemsEnabled, Is.False);
            Assert.That(hand.CanUseItem(P, ItemType.Cigarette), Is.False);
        }

        // ------------------------------------------------------------------ 라이터

        [Test]
        public void Lighter_AllCandlesLit_CannotUse()
        {
            HandState hand = NewHand(Give(P, ItemType.Lighter));
            hand.Advance();

            Assert.That(hand.CanUseItem(P, ItemType.Lighter), Is.False, "꺼진 촛불이 없다");
        }

        [Test]
        public void Lighter_RelightsOneExtinguishedCandle_NotBeyondStart()
        {
            HandState hand = NewHand(Give(P, ItemType.Lighter, ItemType.Lighter));
            hand.Candles.Extinguish(P);
            hand.Candles.Extinguish(P);
            hand.Advance();

            hand.UseItem(P, ItemType.Lighter, null);

            Assert.That(hand.Candles.Get(P), Is.EqualTo(3));
            Assert.That(hand.Candles.GetExtinguished(P), Is.EqualTo(1));
            Assert.That(hand.CanUseItem(P, ItemType.Lighter), Is.False, "한 판에 1번");
        }

        [Test]
        public void CandleLedger_Relight_CannotExceedStart()
        {
            var candles = new CandleLedger(4, 5);

            Assert.That(candles.CanRelight(P), Is.False);
            Assert.Throws<InvalidOperationException>(() => candles.Relight(P));
            candles.Extinguish(O);
            candles.Relight(O);
            Assert.That(candles.Get(O), Is.EqualTo(5));
            Assert.That(candles.CanRelight(O), Is.False);
        }

        // ------------------------------------------------------------------ 담배

        [Test]
        public void Cigarette_PeeksOneOfOpponentsHoleCards()
        {
            HandState hand = NewHand(Give(P, ItemType.Cigarette));
            hand.Advance();

            ItemUse use = hand.UseItem(P, ItemType.Cigarette, new GameRandom(2));

            Assert.That(hand.GetHoleCards(O), Has.Member(use.PeekedCard));
            Assert.That(hand.GetHoleCards(O)[use.PeekedIndex], Is.EqualTo(use.PeekedCard));
            Assert.That(hand.GetPeekedCard(P), Is.EqualTo(use.PeekedCard));
            Assert.That(hand.GetPeekedCard(O), Is.Null);
        }

        // ------------------------------------------------------------------ 각성제

        [Test]
        public void Stimulant_NotDuringBetting_OnlyForShooterBeforeFiring()
        {
            ItemInventory items = Give(P, ItemType.Stimulant);
            items.TryAdd(O, ItemType.Stimulant);
            HandState hand = NewHand(items);
            hand.Advance();

            Assert.That(hand.CanUseItem(P, ItemType.Stimulant), Is.False, "베팅 중에는 쓰지 않는다");
            ToShowdown(hand);
            Assert.That(hand.Shooter, Is.EqualTo(P));
            Assert.That(hand.CanUseItem(P, ItemType.Stimulant), Is.True);
            Assert.That(hand.CanUseItem(O, ItemType.Stimulant), Is.False, "진 쪽은 쓸 수 없다");
            Assert.That(hand.GetUsableItems(P), Is.EqualTo(new[] { ItemType.Stimulant }));
        }

        [Test]
        public void Stimulant_TwoHeld_OnlyOneExtraPull()
        {
            HandState hand = NewHand(Give(P, ItemType.Stimulant, ItemType.Stimulant));
            ToShowdown(hand);

            hand.UseItem(P, ItemType.Stimulant, null);

            Assert.That(hand.CanUseItem(P, ItemType.Stimulant), Is.False);
            Assert.That(hand.PullCount, Is.EqualTo(2), "한 판에 방아쇠는 최대 2번");
        }

        [Test]
        public void Revolver_Chances_MatchDesignTable()
        {
            Assert.That(Revolver.HitChance(3), Is.EqualTo(0.5).Within(1e-9));
            Assert.That(Revolver.HitChance(6), Is.EqualTo(1.0).Within(1e-9));
            Assert.That(Revolver.HitChance(1, 2), Is.EqualTo(1 / 3d).Within(1e-9));
            Assert.That(Revolver.HitChance(2, 2), Is.EqualTo(0.6).Within(1e-9));
            Assert.That(Revolver.HitChance(3, 2), Is.EqualTo(0.8).Within(1e-9));
            Assert.That(Revolver.HitChance(4, 2), Is.EqualTo(14 / 15d).Within(1e-9));
            Assert.That(Revolver.HitChance(5, 2), Is.EqualTo(1.0).Within(1e-9));
            Assert.That(Revolver.AllHitChance(3, 2), Is.EqualTo(0.2).Within(1e-9));
            Assert.That(Revolver.AllHitChance(6, 2), Is.EqualTo(1.0).Within(1e-9));
            Assert.That(Revolver.ExpectedHits(3, 2), Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void Revolver_Load_PutsBulletsInDistinctChambers()
        {
            var random = new GameRandom(3);
            for (int loaded = 0; loaded <= 6; loaded++)
            {
                bool[] chambers = Revolver.Load(loaded, random);
                int count = 0;
                foreach (bool chamber in chambers)
                {
                    count += chamber ? 1 : 0;
                }

                Assert.That(chambers.Length, Is.EqualTo(6));
                Assert.That(count, Is.EqualTo(loaded));
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => Revolver.Load(7, random));
        }

        // ------------------------------------------------------------------ AI 아이템 판단 (CLAUDE.md 5-3)

        [Test]
        public void AI_Lighter_OnlyWhenTwoOrFewerCandles()
        {
            AIPersonality personality = AIPersonality.Default(OpponentId.Player4);
            var usable = new[] { ItemType.Lighter };

            Assert.That(AIBrain.ChooseItem(usable, 3, 0.5, personality), Is.Null);
            Assert.That(AIBrain.ChooseItem(usable, 2, 0.5, personality), Is.EqualTo(ItemType.Lighter));
            Assert.That(AIBrain.ChooseItem(usable, 1, 0.9, personality), Is.EqualTo(ItemType.Lighter));
        }

        [TestCase(0.39, false)]
        [TestCase(0.40, true)]
        [TestCase(0.55, true)]
        [TestCase(0.60, true)]
        [TestCase(0.61, false)]
        public void AI_Cigarette_WhenEquityIsAmbiguous(double equity, bool uses)
        {
            ItemType? item = AIBrain.ChooseItem(new[] { ItemType.Cigarette }, 4, equity, AIPersonality.Default(OpponentId.Player2));

            Assert.That(item.HasValue, Is.EqualTo(uses));
        }

        [Test]
        public void AI_Cigarette_NotTwiceAfterPeek()
        {
            Assert.That(AIBrain.ChooseItem(new[] { ItemType.Cigarette }, 4, 0.5, AIPersonality.Default(OpponentId.Player2), true), Is.Null);
        }

        [TestCase(2, false)]
        [TestCase(3, true)]
        [TestCase(6, true)]
        public void AI_Stimulant_WhenLoadIsThreeOrMore(int load, bool uses)
        {
            Assert.That(AIBrain.ChooseStimulant(load, true, AIPersonality.Default(OpponentId.Player3)), Is.EqualTo(uses));
            Assert.That(AIBrain.ChooseStimulant(load, false, AIPersonality.Default(OpponentId.Player3)), Is.False);
        }

        [Test]
        public void AI_Swap_NewKind_ReplacesDuplicate()
        {
            var held = new[] { ItemType.Stimulant, ItemType.Stimulant };
            ItemType? discard = AIBrain.ChooseSwap(held, new[] { ItemType.Stimulant }, ItemType.Cigarette, 4, 4);

            Assert.That(discard, Is.EqualTo(ItemType.Stimulant));
        }

        [Test]
        public void AI_Swap_HurtTakesLighter()
        {
            var held = new[] { ItemType.Cigarette, ItemType.Stimulant };
            ItemType? discard = AIBrain.ChooseSwap(held, new[] { ItemType.Cigarette, ItemType.Stimulant }, ItemType.Lighter, 3, 4);

            Assert.That(discard, Is.EqualTo(ItemType.Cigarette));
        }

        [Test]
        public void AI_Swap_OtherwiseSkips()
        {
            var held = new[] { ItemType.Cigarette, ItemType.Stimulant };

            Assert.That(AIBrain.ChooseSwap(held, new[] { ItemType.Cigarette }, ItemType.Stimulant, 4, 4), Is.Null);
            Assert.That(AIBrain.ChooseSwap(held, new[] { ItemType.Cigarette, ItemType.Stimulant }, ItemType.Lighter, 4, 4), Is.Null, "다치지 않았으면 라이터를 받지 않는다");
        }

        // ------------------------------------------------------------------ 시뮬레이터

        [Test]
        public void Simulator_MatchesEnd_WithBulletRoulette()
        {
            foreach (OpponentId opponent in new[] { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper })
            {
                SimulationSummary summary = MatchSimulator.RunMany("test_" + opponent, MatchConfig.For(opponent),
                    new AIPersonality(0.35, 0.6, 0.1, 1, 1, true), AIPersonality.Default(opponent), 40, 11, 100);

                Assert.That(summary.Matches, Is.EqualTo(40));
                Assert.That(summary.AverageHands, Is.LessThan(30), opponent + ": 승부가 너무 길다");
                Assert.That(summary.ShotsPerHand, Is.GreaterThan(0));
                Assert.That(summary.FoldShotsPerHand, Is.GreaterThan(0), opponent + ": 포기한 상대에게도 쏜다");
            }
        }
    }
}
