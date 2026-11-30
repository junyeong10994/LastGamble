using System.Collections;
using System.Collections.Generic;
using System.IO;
using LastGamble.Core;
using LastGamble.Data;
using LastGamble.Game;
using LastGamble.Tools;
using LastGamble.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LastGamble.Tests
{
    public class GameFlowPlayTests
    {
        private const float TimeScale = 16f;
        private const float TimeoutSeconds = 1500f;

        [SetUp]
        public void SetUp()
        {
            AudioListener.volume = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            AudioListener.volume = 1f;
            Time.timeScale = 1f;
            GameFlowManager.Test = null;
            SaveData.ResetAll();
            SaveData.Enabled = true;
        }

        [UnityTest]
        [Timeout(1600000)]
        public IEnumerator AutoPlay_FullGauntlet_ReachesEnding()
        {
            GameFlowManager.Test = new GameFlowManager.TestOptions { AutoPlay = true, Seed = 20261129, Pace = 0.4f };
            Time.timeScale = TimeScale;
            SceneManager.LoadScene("Game");
            yield return null;
            yield return null;

            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            Assert.That(flow, Is.Not.Null, "Game 씬에 GameFlowManager가 없다");
            MatchController controller = flow.MatchController;
            var hud = Object.FindFirstObjectByType<HUD>(FindObjectsInactive.Include);
            var playerHand = hud.transform.Find("PlayerHand").GetComponent<Text>();
            Assert.That(hud.transform.Find("Action"), Is.Null);
            string captureDir = CaptureUtil.GetCommandLineArg("-captureDir");
            var captured = new HashSet<string>();

            var matches = new List<(OpponentId opponent, MatchOutcome outcome)>();
            flow.MatchFinished += (opponent, outcome) => matches.Add((opponent, outcome));
            var flowSteps = new List<string>();
            flow.FlowStep += step =>
            {
                flowSteps.Add(step);
                if (captureDir != null)
                {
                    CaptureUtil.Capture(Camera.main, Path.Combine(captureDir, "flow-" + step + ".png"));
                }
            };

            var steps = new List<string>();
            int foldShotChances = 0;
            int foldShotsFired = 0;
            int reaperHandsWithCommunity = 0;
            int normalHandsWithBetAfterCommunity = 0;
            controller.Step += step =>
            {
                if (step == "HandStart")
                {
                    steps.Clear();
                }

                if (step == "FoldShotChoice")
                {
                    foldShotChances++;
                }

                if (step == "Dealt" || step == "HandEnd")
                {
                    Assert.That(playerHand.text, Is.Empty);
                }
                else if (step == "Community")
                {
                    HandState hand = controller.Match.CurrentHand;
                    IReadOnlyList<Card> hole = hand.GetHoleCards(Seat.Player);
                    HandValue expected = HandEvaluator.Evaluate(hole[0], hole[1], hand.Community);
                    Assert.That(playerHand.text, Is.EqualTo("내 족보 · " + expected.Rank.ToKoreanName() + " (합 " + expected.Sum + ")"));
                }

                steps.Add(step);
                if (step == "HandEnd")
                {
                    int community = steps.IndexOf("Community");
                    if (community >= 0)
                    {
                        bool betAfter = steps.LastIndexOf("Bet") > community;
                        if (controller.Opponent == OpponentId.Reaper)
                        {
                            Assert.That(betAfter, Is.False, "사신전인데 공용 카드 공개 뒤에 베팅이 있었다");
                            reaperHandsWithCommunity++;
                        }
                        else if (betAfter)
                        {
                            normalHandsWithBetAfterCommunity++;
                        }
                    }
                }

                string key = controller.Opponent + "-" + step;
                bool interesting = step == "Dealt" || step == "Showdown" || step == "ItemsGiven" || step == "FireStart" || step == "Loaded"
                    || step == "PlayerDown" || step == "OpponentDown";
                if (captureDir != null && interesting && captured.Add(key))
                {
                    CaptureUtil.Capture(Camera.main, Path.Combine(captureDir, "flow-" + key + ".png"));
                }
            };

            var itemUses = new Dictionary<ItemType, int> { [ItemType.Lighter] = 0, [ItemType.Cigarette] = 0, [ItemType.Stimulant] = 0 };
            int player2ItemUses = 0;
            controller.ItemUsed += use =>
            {
                itemUses[use.Item]++;
                if (controller.Opponent == OpponentId.Player2)
                {
                    player2ItemUses++;
                }

                if (captureDir != null && captured.Add("item-" + use.Item))
                {
                    CaptureUtil.Capture(Camera.main, Path.Combine(captureDir, "flow-item-" + use.Item + ".png"));
                }
            };

            int swaps = 0;
            controller.ItemSwapped += (seat, discarded, taken) => swaps++;

            int shots = 0;
            int loaded = 0;
            int hits = 0;
            int maxPulls = 0;
            controller.ShotFired += shot =>
            {
                shots++;
                loaded += shot.Loaded;
                hits += shot.CandlesLost;
                maxPulls = Mathf.Max(maxPulls, shot.Pulls.Count);
                Assert.That(shot.Loaded, Is.InRange(1, 6), "장전은 1~6발");
                Assert.That(shot.Pulls.Count, Is.InRange(1, 2), "한 판에 방아쇠는 최대 2번");
            };

            int hands = 0;
            controller.HandFinished += hand =>
            {
                hands++;
                if (hand.Result.Reason == HandEndReason.Fold && hand.Result.Shot != null)
                {
                    foldShotsFired++;
                    Assert.That(hand.Result.Shot.Loaded, Is.InRange(1, 2), "포기한 상대에게는 최대 2발");
                    Assert.That(hand.Result.Shot.Pulls.Count, Is.EqualTo(1), "포기한 상대에게는 방아쇠 한 번");
                }

                CandleLedger ledger = controller.Match.Candles;
                BulletLedger bullets = controller.Match.Bullets;
                Assert.That(bullets.Pot, Is.EqualTo(0), "판이 끝났는데 판돈이 남아 있다");
                Assert.That(controller.Table.GetLitCandleCount(Seat.Player), Is.EqualTo(ledger.Get(Seat.Player)), "주인공 촛불 연출 불일치");
                Assert.That(controller.Table.GetLitCandleCount(Seat.Opponent), Is.EqualTo(ledger.Get(Seat.Opponent)), "상대 촛불 연출 불일치");
                Assert.That(controller.Table.GetCandleCount(Seat.Player), Is.EqualTo(ledger.GetStarting(Seat.Player)), "꺼진 촛불도 자리에 남는다");
                if (!controller.Match.IsOver)
                {
                    Assert.That(controller.Table.GetBulletCount(Seat.Player), Is.EqualTo(bullets.Get(Seat.Player)), "주인공 총알 연출 불일치");
                    Assert.That(controller.Table.GetBulletCount(Seat.Opponent), Is.EqualTo(bullets.Get(Seat.Opponent)), "상대 총알 연출 불일치");
                }

                Assert.That(controller.Table.PotBulletCount, Is.EqualTo(0), "판돈 자리에 총알이 남아 있다");
                if (controller.Match.Items != null)
                {
                    Assert.That(controller.Match.Items.Get(Seat.Player).Count, Is.LessThanOrEqualTo(3), "아이템 칸은 3개");
                    Assert.That(controller.Table.GetItemCount(Seat.Player), Is.EqualTo(controller.Match.Items.Get(Seat.Player).Count), "주인공 아이템 연출 불일치");
                    Assert.That(controller.Table.GetItemCount(Seat.Opponent), Is.EqualTo(controller.Match.Items.Get(Seat.Opponent).Count), "상대 아이템 연출 불일치");
                }
            };

            float start = Time.realtimeSinceStartup;
            GameFlowState lastState = flow.State;
            float stateEnteredAt = Time.time;
            int transitions = 0;
            var music = controller.Audio.transform.Find("Music").GetComponent<AudioSource>();
            var tracks = new HashSet<string>();
            while (!flow.IsFinished)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(TimeoutSeconds), "연전이 제한 시간 안에 끝나지 않았다");
                if (music.isPlaying)
                {
                    tracks.Add(music.clip.name);
                }
                if (flow.State != lastState)
                {
                    lastState = flow.State;
                    stateEnteredAt = Time.time;
                    if (lastState == GameFlowState.Transition)
                    {
                        transitions++;
                    }
                }

                if (captureDir != null && lastState == GameFlowState.Transition && Time.time - stateEnteredAt > 1.6f && captured.Add("state-Transition-" + transitions))
                {
                    CaptureUtil.Capture(Camera.main, Path.Combine(captureDir, "flow-Transition-" + transitions + ".png"));
                }

                bool panelState = lastState == GameFlowState.GameOver || lastState == GameFlowState.Ending;
                if (captureDir != null && panelState && Time.time - stateEnteredAt > 1.2f && captured.Add("state-" + lastState))
                {
                    CaptureUtil.Capture(Camera.main, Path.Combine(captureDir, "flow-" + lastState + ".png"));
                }

                yield return null;
            }

            Assert.That(tracks, Is.EquivalentTo(new[] { "BGM_Gambling", "BGM_Reaper", "BGM_Ending" }));
            Assert.That(matches.Count, Is.GreaterThanOrEqualTo(4));
            for (int i = 1; i < matches.Count; i++)
            {
                int previous = System.Array.IndexOf(GameFlowManager.Gauntlet, matches[i - 1].opponent);
                int current = System.Array.IndexOf(GameFlowManager.Gauntlet, matches[i].opponent);
                int expected = matches[i - 1].outcome == MatchOutcome.PlayerWon ? previous + 1 : previous;
                Assert.That(current, Is.EqualTo(expected), "승부 " + i + "의 상대 순서가 틀렸다");
            }

            Assert.That(matches[matches.Count - 1].opponent, Is.EqualTo(OpponentId.Reaper));
            Assert.That(matches[matches.Count - 1].outcome, Is.EqualTo(MatchOutcome.PlayerWon));
            Assert.That(flow.Defeated, Is.EqualTo(GameFlowManager.Gauntlet));
            Assert.That(reaperHandsWithCommunity, Is.GreaterThan(0), "사신전 규칙을 확인할 판이 없었다");
            Assert.That(transitions, Is.EqualTo(3), "이길 때마다 로비 없이 다음 상대로 넘어가야 한다 (2→3→4→사신)");
            Assert.That(flowSteps, Is.EqualTo(new[] { "IntroAwake", "OpponentTaken", "OpponentTaken", "OpponentTaken", "EndingStill" }), "인트로·상대 퇴장·엔딩 연출 단계");
            Assert.That(SaveData.GetDefeated().Count, Is.EqualTo(4), "이긴 상대가 (테스트용 메모리) 기록에 남아야 한다");
            Assert.That(SaveData.EndingSeen, Is.True);
            Assert.That(itemUses[ItemType.Lighter] + itemUses[ItemType.Cigarette] + itemUses[ItemType.Stimulant], Is.GreaterThan(0), "아이템이 한 번도 쓰이지 않았다");
            Assert.That(shots, Is.GreaterThan(0), "쇼다운 승자가 한 번도 쏘지 않았다");
            Assert.That(foldShotChances, Is.GreaterThan(0), "포기한 상대를 쏠지 고르는 장면이 한 번도 없었다");
            Assert.That(hits, Is.GreaterThanOrEqualTo(4 + 4 + 4 + 5), "상대 촛불(4·4·4·5)은 총으로만 꺼진다");

            int losses = 0;
            foreach (var match in matches)
            {
                if (match.outcome == MatchOutcome.PlayerLost)
                {
                    losses++;
                }
            }

            Debug.Log("[Test] 연전 완료: 승부 " + matches.Count + "번(패배 " + losses + "), 판 " + hands + "개, 사신전 공용 카드 공개 판 " + reaperHandsWithCommunity
                + ", 일반전 공개 뒤 베팅 판 " + normalHandsWithBetAfterCommunity
                + ", 아이템 사용 라이터 " + itemUses[ItemType.Lighter] + " 담배 " + itemUses[ItemType.Cigarette] + " 각성제 " + itemUses[ItemType.Stimulant]
                + " (첫 승부 " + player2ItemUses + "), 칸이 꽉 차 바꾼 횟수 " + swaps
                + ", 포기한 상대에게 쏠 기회 " + foldShotChances + "번 중 " + foldShotsFired + "번 쏨"
                + ", 발사 " + shots + "번 (평균 장전 " + (shots > 0 ? loaded / (float)shots : 0f).ToString("F1") + "발, 꺼진 촛불 " + hits + ", 방아쇠 최대 " + maxPulls + "번)"
                + ", 실제 소요 " + (Time.realtimeSinceStartup - start).ToString("F1") + "초");
        }
    }
}
