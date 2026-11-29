using System;
using System.Collections.Generic;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    /// <summary>한 판 (CLAUDE.md 4-4, 총알 룰렛): 배분 → 베팅 → 공용 카드 → 베팅 → 쇼다운 → 발사 → 총알 지급.</summary>
    public class HandStateTests
    {
        private const Seat P = Seat.Player;
        private const Seat O = Seat.Opponent;

        /// <summary>
        /// 선=주인공일 때 배분 순서: 주인공, 상대, 주인공, 상대, 그다음 공용 카드.
        /// </summary>
        private static HandState NewHand(Seat first, bool reaperRule, params Card[] deckTopFirst)
        {
            return NewHand(first, reaperRule, 5, 5, null, deckTopFirst);
        }

        private static HandState NewHand(Seat first, bool reaperRule, int playerBullets, int opponentBullets, ItemInventory items, params Card[] deckTopFirst)
        {
            var candles = new CandleLedger(4, 4);
            var bullets = new BulletLedger(playerBullets, opponentBullets);
            return new HandState(first, candles, bullets, Deck.FromTopDown(deckTopFirst), reaperRule, items, RuleConfig.Default);
        }

        /// <summary>주인공 W3·W4 + 공용 W5 = 촛불 행렬, 상대 B1·B8 = 없음 → 주인공 승리.</summary>
        private static HandState PlayerWinsHand(int playerBullets = 5, int opponentBullets = 5, ItemInventory items = null)
        {
            return NewHand(P, false, playerBullets, opponentBullets, items, Card.White(3), Card.Black(1), Card.White(4), Card.Black(8), Card.White(5));
        }

        private static void CheckCheck(HandState hand)
        {
            hand.Bet(hand.First, BetAction.CheckCall);
            hand.Bet(hand.Second, BetAction.CheckCall);
        }

        private static void PlayToShowdown(HandState hand)
        {
            hand.Advance(); // 배분
            CheckCheck(hand);
            hand.Advance(); // 공용 카드
            CheckCheck(hand);
            hand.Advance(); // 쇼다운
        }

        [Test]
        public void NoAnte_DealFirst()
        {
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.White(5));

            Assert.That(hand.Phase, Is.EqualTo(HandPhase.Deal));
            hand.Advance();

            Assert.That(hand.Phase, Is.EqualTo(HandPhase.FirstBetting));
            Assert.That(hand.Bullets.Pot, Is.EqualTo(0), "참가비 없음");
            Assert.That(hand.Bullets.Get(P), Is.EqualTo(5));
        }

        [Test]
        public void Deal_AlternatesFirstSecondFirstSecond()
        {
            Card c0 = Card.White(1), c1 = Card.Black(2), c2 = Card.White(3), c3 = Card.Black(4);
            HandState hand = NewHand(O, false, c0, c1, c2, c3, Card.White(9));

            hand.Advance(); // 배분

            Assert.That(hand.Phase, Is.EqualTo(HandPhase.FirstBetting));
            Assert.That(hand.GetHoleCards(O), Is.EqualTo(new[] { c0, c2 }));
            Assert.That(hand.GetHoleCards(P), Is.EqualTo(new[] { c1, c3 }));
            var seats = new List<Seat>();
            foreach (DealtCard dealt in hand.DealOrder)
            {
                seats.Add(dealt.Seat);
            }

            Assert.That(seats, Is.EqualTo(new[] { O, P, O, P }));
            Assert.That(hand.CurrentRound.First, Is.EqualTo(O));
        }

        [Test]
        public void NormalRule_PhaseOrder_CommunityBeforeSecondBetting()
        {
            Card community = Card.Black(9);
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), community);
            hand.Advance();

            CheckCheck(hand);
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.RevealCommunity));
            Assert.That(hand.Community, Is.Null);

            hand.Advance();
            Assert.That(hand.Community, Is.EqualTo(community));
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.SecondBetting));
            Assert.That(hand.CurrentRound, Is.SameAs(hand.SecondRound));
            Assert.That(hand.SecondRound.First, Is.EqualTo(P));

            CheckCheck(hand);
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.Showdown));
        }

        [Test]
        public void ReaperRule_CommunityRevealedAfterSecondBetting()
        {
            HandState hand = NewHand(P, true, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
            hand.Advance();

            CheckCheck(hand);
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.SecondBetting));
            Assert.That(hand.Community, Is.Null);

            CheckCheck(hand);
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.RevealCommunity));
            Assert.That(hand.Community, Is.Null);

            hand.Advance();
            Assert.That(hand.Community, Is.EqualTo(Card.Black(9)));
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.Showdown));
        }

        [Test]
        public void Fold_OpponentTakesBullets_MayShootOneBullet_DeclineThenFolderGetsTwo()
        {
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
            hand.Advance();

            hand.Bet(P, BetAction.Raise); // P 1발
            hand.Bet(O, BetAction.Raise); // O 2발
            hand.Bet(P, BetAction.Fold);

            Assert.That(hand.IsAwaitingShot, Is.True, "포기해도 이긴 쪽은 쏠지 고른다");
            Assert.That(hand.IsFoldShot, Is.True);
            Assert.That(hand.Shooter, Is.EqualTo(O));
            Assert.That(hand.MaxLoad, Is.EqualTo(2), "포기한 상대에게는 최대 2발");
            Assert.That(hand.Community, Is.Null);
            Assert.That(hand.Result.Reason, Is.EqualTo(HandEndReason.Fold));
            Assert.That(hand.Result.Winner, Is.EqualTo(O));
            Assert.That(hand.Result.FoldedBy, Is.EqualTo(P));
            Assert.That(hand.Result.Pot, Is.EqualTo(3));
            Assert.That(hand.Bullets.Get(O), Is.EqualTo(5 - 2 + 3), "판돈은 쏘기 전에 가져온다");

            hand.DeclineShot();

            Assert.That(hand.IsComplete, Is.True);
            Assert.That(hand.Result.Shot, Is.Null);
            Assert.That(hand.Result.GetGranted(P), Is.EqualTo(2), "포기한 쪽은 +2");
            Assert.That(hand.Result.GetGranted(O), Is.EqualTo(3));
            Assert.That(hand.Bullets.Get(P), Is.EqualTo(5 - 1 + 2));
            Assert.That(hand.Bullets.Get(O), Is.EqualTo(5 - 2 + 3 + 3));
            Assert.That(hand.Bullets.Pot, Is.EqualTo(0));
            Assert.That(hand.Candles.Get(P), Is.EqualTo(4), "쏘지 않으면 촛불은 그대로");
        }

        [Test]
        public void FoldShot_OneBullet_HitsOneInSix_BulletSpent()
        {
            var random = new GameRandom(9);
            const int trials = 3000;
            int hits = 0;
            for (int i = 0; i < trials; i++)
            {
                HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
                hand.Advance();
                hand.Bet(P, BetAction.Fold);
                Assert.That(hand.IsFoldShot, Is.True);

                ShotResult shot = hand.Fire(1, random);
                Assert.That(shot.Shooter, Is.EqualTo(O));
                Assert.That(shot.Pulls.Count, Is.EqualTo(1));
                Assert.That(hand.IsComplete, Is.True);
                Assert.That(hand.Bullets.Get(O), Is.EqualTo(5 - 1 + 3), "넣은 1발은 사라지고 +3");
                hits += shot.CandlesLost;
            }

            Assert.That(hits / (double)trials, Is.EqualTo(1 / 6d).Within(0.025));
        }

        [Test]
        public void FoldShot_CannotLoadMoreThanTwo_NoStimulant()
        {
            var items = new ItemInventory(2);
            items.TryAdd(O, ItemType.Stimulant);
            HandState hand = NewHand(P, false, 5, 5, items, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
            hand.Advance();
            hand.Bet(P, BetAction.Fold);

            Assert.That(hand.CanUseItem(O, ItemType.Stimulant), Is.False, "포기한 상대에게는 각성제를 못 쓴다");
            Assert.Throws<ArgumentOutOfRangeException>(() => hand.Fire(3, new GameRandom(1)));
            ShotResult shot = hand.Fire(2, new GameRandom(1));
            Assert.That(shot.Loaded, Is.EqualTo(2));
            Assert.That(shot.Pulls.Count, Is.EqualTo(1), "방아쇠는 한 번");
        }

        [Test]
        public void FoldNotAllowed_FoldIsNotLegal()
        {
            var hand = new HandState(P, new CandleLedger(4, 4), new BulletLedger(5, 5),
                Deck.FromTopDown(new[] { Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9) }), false, null, RuleConfig.Default, new[] { false, true });
            hand.Advance();

            Assert.That(hand.IsFoldAllowed(P), Is.False);
            Assert.That(hand.CurrentRound.CanFold, Is.False);
            Assert.That(hand.CurrentRound.GetLegalActions(), Has.No.Member(BetAction.Fold));
            Assert.Throws<InvalidOperationException>(() => hand.Bet(P, BetAction.Fold));
            hand.Bet(P, BetAction.Raise);
            Assert.That(hand.CurrentRound.CanFold, Is.True, "상대는 포기할 수 있다");
        }

        [Test]
        public void FoldShot_WinnerWithoutBullets_NoShot()
        {
            HandState hand = NewHand(P, false, 5, 0, null, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
            hand.Advance();

            hand.Bet(P, BetAction.Fold);

            Assert.That(hand.IsComplete, Is.True, "총알이 없으면 쏠 수 없다");
            Assert.That(hand.Bullets.Get(O), Is.EqualTo(3));
        }

        [Test]
        public void FoldShot_DisabledByRule_FoldEndsWithoutShot()
        {
            var rules = new RuleConfig(foldShotMaxLoad: 0);
            var hand = new HandState(P, new CandleLedger(4, 4), new BulletLedger(5, 5),
                Deck.FromTopDown(new[] { Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9) }), false, null, rules);
            hand.Advance();

            hand.Bet(P, BetAction.Fold);

            Assert.That(hand.IsComplete, Is.True);
        }

        [Test]
        public void ShowdownShot_CannotDecline()
        {
            HandState hand = PlayerWinsHand();
            PlayToShowdown(hand);

            Assert.That(hand.IsFoldShot, Is.False);
            Assert.Throws<InvalidOperationException>(() => hand.DeclineShot(), "쇼다운 승자는 반드시 쏜다");
        }

        [Test]
        public void Fold_WithoutRaise_StillCostsOneBulletOfIncome()
        {
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
            hand.Advance();

            hand.Bet(P, BetAction.Fold);
            hand.DeclineShot();

            Assert.That(hand.Result.Pot, Is.EqualTo(0));
            Assert.That(hand.Bullets.Get(P), Is.EqualTo(5 + 2));
            Assert.That(hand.Bullets.Get(O), Is.EqualTo(5 + 3));
        }

        [Test]
        public void Showdown_WinnerTakesPot_ThenMustFire()
        {
            HandState hand = PlayerWinsHand();
            hand.Advance();
            hand.Bet(P, BetAction.Raise);
            hand.Bet(O, BetAction.CheckCall);
            hand.Advance();
            CheckCheck(hand);
            hand.Advance();

            Assert.That(hand.Phase, Is.EqualTo(HandPhase.Firing));
            Assert.That(hand.IsComplete, Is.False);
            Assert.That(hand.Shooter, Is.EqualTo(P));
            Assert.That(hand.Result.Winner, Is.EqualTo(P));
            Assert.That(hand.Result.Pot, Is.EqualTo(2));
            Assert.That(hand.Result.PlayerHand.Value.Rank, Is.EqualTo(HandRank.StraightFlush));
            Assert.That(hand.Result.OpponentHand.Value.Rank, Is.EqualTo(HandRank.None));
            Assert.That(hand.Bullets.Get(P), Is.EqualTo(6), "5 - 1 + 판돈 2");
            Assert.That(hand.MaxLoad, Is.EqualTo(6));
            Assert.That(hand.PullCount, Is.EqualTo(1));
        }

        [Test]
        public void Fire_SixBullets_AlwaysHits_BulletsVanish_ThenGrant()
        {
            HandState hand = PlayerWinsHand(6, 5);
            PlayToShowdown(hand);

            ShotResult shot = hand.Fire(6, new GameRandom(3));

            Assert.That(shot.Shooter, Is.EqualTo(P));
            Assert.That(shot.Target, Is.EqualTo(O));
            Assert.That(shot.Pulls, Is.EqualTo(new[] { true }));
            Assert.That(shot.CandlesLost, Is.EqualTo(1));
            Assert.That(hand.Candles.Get(O), Is.EqualTo(3));
            Assert.That(hand.IsComplete, Is.True);
            Assert.That(hand.Result.Shot, Is.SameAs(shot));
            Assert.That(hand.Bullets.Get(P), Is.EqualTo(0 + 3), "넣은 6발은 사라지고 +3");
            Assert.That(hand.Bullets.Get(O), Is.EqualTo(5 + 3));
        }

        [Test]
        public void Fire_LoadOutOfRange_Throws()
        {
            HandState hand = PlayerWinsHand(3, 5);
            PlayToShowdown(hand);

            Assert.That(hand.MaxLoad, Is.EqualTo(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => hand.Fire(0, new GameRandom(1)), "최소 1발");
            Assert.Throws<ArgumentOutOfRangeException>(() => hand.Fire(4, new GameRandom(1)), "가진 총알까지");
        }

        [Test]
        public void Fire_MatchesChamberLayout()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                HandState hand = PlayerWinsHand();
                PlayToShowdown(hand);
                ShotResult shot = hand.Fire(3, new GameRandom(seed));

                int loaded = 0;
                foreach (bool chamber in shot.Chambers)
                {
                    loaded += chamber ? 1 : 0;
                }

                Assert.That(loaded, Is.EqualTo(3));
                Assert.That(shot.Pulls.Count, Is.EqualTo(1));
                Assert.That(shot.Pulls[0], Is.EqualTo(shot.Chambers[shot.StartChamber]));
                Assert.That(hand.Candles.Get(O), Is.EqualTo(shot.Pulls[0] ? 3 : 4));
            }
        }

        [Test]
        public void Fire_Statistics_HitRateIsLoadedOverSix()
        {
            var random = new GameRandom(77);
            const int trials = 3000;
            int hits = 0;
            for (int i = 0; i < trials; i++)
            {
                HandState hand = PlayerWinsHand();
                PlayToShowdown(hand);
                hits += hand.Fire(2, random).CandlesLost;
            }

            Assert.That(hits / (double)trials, Is.EqualTo(2 / 6d).Within(0.03));
        }

        [Test]
        public void Stimulant_SecondPullNextChamber_HitsCount()
        {
            var items = new ItemInventory(2);
            items.TryAdd(P, ItemType.Stimulant);
            HandState hand = PlayerWinsHand(6, 5, items);
            PlayToShowdown(hand);

            Assert.That(hand.CanUseItem(P, ItemType.Stimulant), Is.True);
            hand.UseItem(P, ItemType.Stimulant, null);
            Assert.That(hand.PullCount, Is.EqualTo(2));
            ShotResult shot = hand.Fire(6, new GameRandom(5));

            Assert.That(shot.Pulls, Is.EqualTo(new[] { true, true }), "6발이면 두 번 다 맞는다 (맞아도 멈추지 않음)");
            Assert.That(shot.CandlesLost, Is.EqualTo(2));
            Assert.That(shot.UsedStimulant, Is.True);
            Assert.That(hand.Candles.Get(O), Is.EqualTo(2));
        }

        [Test]
        public void Stimulant_SecondPullUsesNextChamber_NoRespin()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var items = new ItemInventory(2);
                items.TryAdd(P, ItemType.Stimulant);
                HandState hand = PlayerWinsHand(6, 5, items);
                PlayToShowdown(hand);
                hand.UseItem(P, ItemType.Stimulant, null);
                ShotResult shot = hand.Fire(3, new GameRandom(seed));

                Assert.That(shot.Pulls.Count, Is.EqualTo(2));
                Assert.That(shot.Pulls[0], Is.EqualTo(shot.Chambers[shot.StartChamber]));
                Assert.That(shot.Pulls[1], Is.EqualTo(shot.Chambers[(shot.StartChamber + 1) % 6]));
                Assert.That(shot.CandlesLost, Is.EqualTo(shot.Hits));
            }
        }

        [Test]
        public void Fire_StopsWhenTargetHasNoCandles()
        {
            var items = new ItemInventory(2);
            items.TryAdd(P, ItemType.Stimulant);
            HandState hand = PlayerWinsHand(6, 5, items);
            hand.Candles.Extinguish(O);
            hand.Candles.Extinguish(O);
            hand.Candles.Extinguish(O); // 상대 촛불 1개
            PlayToShowdown(hand);
            hand.UseItem(P, ItemType.Stimulant, null);

            ShotResult shot = hand.Fire(6, new GameRandom(1));

            Assert.That(shot.Pulls.Count, Is.EqualTo(1), "쓰러지면 그 자리에서 멈춘다");
            Assert.That(hand.Candles.Get(O), Is.EqualTo(0));
        }

        [Test]
        public void Showdown_Tie_ReturnsBullets_NoShot()
        {
            // 주인공 W2, B3 / 상대 B2, W3 / 공용 W4 → 둘 다 행렬, 합 9
            HandState hand = NewHand(P, false, Card.White(2), Card.Black(2), Card.Black(3), Card.White(3), Card.White(4));
            hand.Advance();
            CheckCheck(hand);
            hand.Advance();
            hand.Bet(P, BetAction.CheckCall);
            hand.Bet(O, BetAction.Raise);
            hand.Bet(P, BetAction.CheckCall);
            hand.Advance();

            Assert.That(hand.IsComplete, Is.True, "무승부면 발사 없음");
            Assert.That(hand.Result.IsSplit, Is.True);
            Assert.That(hand.Result.Winner, Is.Null);
            Assert.That(hand.Result.Pot, Is.EqualTo(2));
            Assert.That(hand.Result.Shot, Is.Null);
            Assert.That(hand.Bullets.Get(P), Is.EqualTo(5 + 3));
            Assert.That(hand.Bullets.Get(O), Is.EqualTo(5 + 3));
        }

        [Test]
        public void Advance_DuringBettingOrFiring_Throws()
        {
            HandState hand = PlayerWinsHand();
            hand.Advance();
            Assert.Throws<InvalidOperationException>(() => hand.Advance());

            CheckCheck(hand);
            hand.Advance();
            CheckCheck(hand);
            hand.Advance();
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.Firing));
            Assert.Throws<InvalidOperationException>(() => hand.Advance());
        }

        [Test]
        public void Fire_OutsideFiring_Throws()
        {
            HandState hand = PlayerWinsHand();

            Assert.Throws<InvalidOperationException>(() => hand.Fire(1, new GameRandom(1)));
        }

        [Test]
        public void Bet_OutsideBetting_Throws()
        {
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));

            Assert.Throws<InvalidOperationException>(() => hand.Bet(P, BetAction.CheckCall));
        }

        [Test]
        public void NewHand_WithUnsettledPot_Throws()
        {
            var bullets = new BulletLedger(5, 5);
            bullets.Bet(P, 1);

            Assert.Throws<InvalidOperationException>(() => new HandState(P, new CandleLedger(4, 4), bullets, Deck.CreateShuffled(new GameRandom(1)), false));
        }
    }
}
