using System.Collections;
using System.Collections.Generic;
using LastGamble.Core;
using LastGamble.Data;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 카드·촛불·총알·아이템·리볼버를 만들고 움직인다. 규칙 판단은 하지 않고, MatchController가 Core 결과대로 호출한다.
    /// 총알 룰렛: 촛불(목숨)은 제자리에서 꺼지고 켜지기만 하고, 총알(판돈)이 자리 ↔ 판돈 사이를 오간다.
    /// </summary>
    public sealed class TableView : MonoBehaviour
    {
        [SerializeField] private TableLayout layout;
        [SerializeField] private CardArt cardArt;
        [SerializeField] private Material cardFaceMaterial;
        [SerializeField] private Material cardEdgeMaterial;
        [SerializeField] private Material waxMaterial;
        [SerializeField] private Material flameMaterial;
        [Tooltip("아이템·총알·리볼버 임시 모델에 색을 입힐 기본 머티리얼")]
        [SerializeField] private Material litMaterial;
        [Tooltip("촛불이 꺼질 때 나는 연기 (반투명 파티클 머티리얼)")]
        [SerializeField] private Material smokeMaterial;
        [Tooltip("테이블 위 조명 (분위기·촛불 수에 따라 어두워진다)")]
        [SerializeField] private LampFlicker lamp;
        [SerializeField] private AudioDirector audioDirector;
        [SerializeField] private Light playerGlow;
        [SerializeField] private Light opponentGlow;
        [SerializeField] private Light potGlow;
        [SerializeField] private float glowBase = 0.03f;
        [SerializeField] private float glowPerCandle = 0.05f;
        [SerializeField] private float cardFlightTime = 0.5f;
        [SerializeField] private float flipTime = 0.42f;
        [SerializeField] private float bulletMoveTime = 0.45f;
        [Tooltip("쇼다운 때 상대 카드를 주인공 쪽으로 끌어오는 거리 (m)")]
        [SerializeField] private float revealPull = 0.15f;
        [Tooltip("쇼다운 때 상대 카드의 먼 쪽을 들어 주인공 쪽으로 기울이는 각도 (숫자가 잘 보이게)")]
        [SerializeField] private float revealTilt = 34f;

        private readonly Dictionary<int, Material> _faceMaterials = new Dictionary<int, Material>();
        private readonly List<CardView> _cards = new List<CardView>();
        private readonly CardView[,] _hole = new CardView[2, HandState.HoleCardCount];
        private readonly List<CandleView>[] _candles = { new List<CandleView>(), new List<CandleView>() };
        private readonly List<BulletView>[] _bullets = { new List<BulletView>(), new List<BulletView>() };
        private readonly List<BulletView> _pot = new List<BulletView>();
        private readonly List<ItemView>[] _items = { new List<ItemView>(), new List<ItemView>() };
        private readonly Dictionary<Color, Material> _tinted = new Dictionary<Color, Material>();
        private Material _backMaterial;
        private Transform _objects;
        private Light _effectLight;
        private ParticleSystem _smoke;
        private RevolverView _revolver;
        private float _atmosphere = 1f;

        public TableLayout Layout => layout;

        /// <summary>테이블 위 리볼버.</summary>
        public RevolverView Revolver => _revolver;

        /// <summary>켜져 있는 촛불 수 (테스트·확인용).</summary>
        public int GetLitCandleCount(Seat seat)
        {
            int count = 0;
            foreach (CandleView candle in _candles[(int)seat])
            {
                if (candle != null && candle.Lit)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>놓여 있는 촛불 수 (꺼진 것 포함).</summary>
        public int GetCandleCount(Seat seat)
        {
            return _candles[(int)seat].Count;
        }

        public int GetBulletCount(Seat seat)
        {
            return _bullets[(int)seat].Count;
        }

        public int PotBulletCount => _pot.Count;

        private void Awake()
        {
            _objects = new GameObject("TableObjects").transform;
            _objects.SetParent(transform, false);

            // 아이템·총구 불빛 등 잠깐 번쩍이는 빛
            var effect = new GameObject("EffectLight");
            effect.transform.SetParent(transform, false);
            _effectLight = effect.AddComponent<Light>();
            _effectLight.type = LightType.Point;
            _effectLight.range = 1.2f;
            _effectLight.intensity = 0f;
            _effectLight.shadows = LightShadows.None;

            _smoke = CreateSmoke();

            _revolver = RevolverView.Create(_objects, Tint, flameMaterial);
            Transform rest = layout.RevolverRest;
            if (rest != null)
            {
                _revolver.SetRest(rest.position, rest.rotation);
            }
            else
            {
                _revolver.SetRest(layout.Community.position + new Vector3(0.2f, 0.02f, 0.05f), Quaternion.Euler(0f, -90f, 90f));
            }

            _revolver.SnapToRest();
        }

        /// <summary>촛불이 꺼질 때 피어오르는 연기 (손으로 Emit만 한다).</summary>
        private ParticleSystem CreateSmoke()
        {
            var go = new GameObject("CandleSmoke");
            go.transform.SetParent(transform, false);
            var smoke = go.AddComponent<ParticleSystem>();
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = smoke.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.07f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.024f);
            main.startColor = new Color(0.62f, 0.6f, 0.58f, 0.55f);
            main.gravityModifier = -0.03f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            ParticleSystem.EmissionModule emission = smoke.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.004f;
            ParticleSystem.SizeOverLifetimeModule size = smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2.6f));
            ParticleSystem.ColorOverLifetimeModule color = smoke.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            if (smokeMaterial != null)
            {
                renderer.sharedMaterial = smokeMaterial;
            }

            return smoke;
        }

        /// <summary>조명이 순간적으로 어두워진다 (긴장 연출).</summary>
        public void DipLamp(float amount)
        {
            if (lamp != null)
            {
                lamp.Dip(amount);
            }
        }

        /// <summary>상대가 바뀔수록 조명을 어둡고 붉게 (CLAUDE.md 11-2: 분위기를 단계적으로 강화).</summary>
        public void SetAtmosphere(float brightness, Color lampColor)
        {
            _atmosphere = brightness;
            if (lamp != null)
            {
                lamp.SetColor(lampColor);
            }

            UpdateGlow();
        }

        // ------------------------------------------------------------------ 아이템 (CLAUDE.md 4-8)

        public int GetItemCount(Seat seat)
        {
            return _items[(int)seat].Count;
        }

        /// <summary>판 시작: 딜러가 아이템을 건넨다 (비어 있는 첫 칸으로). 자리가 없으면(보유 한도) 테이블 아래로 떨어뜨려 버린다.</summary>
        public IEnumerator GiveItem(Seat seat, ItemType item, bool kept)
        {
            ItemView view = ItemView.Create(_objects, item, Tint);
            view.transform.SetPositionAndRotation(layout.Deck.position, Quaternion.identity);
            Sound(a => a.PlayCandle());
            if (kept)
            {
                view.Slot = FreeSlot(seat);
                _items[(int)seat].Add(view);
                yield return MoveToSlot(seat, view);
                yield break;
            }

            Vector3 near = layout.GetItemPosition(seat, _items[(int)seat].Count);
            yield return Tween.Move(view.transform, near, Quaternion.identity, cardFlightTime, 0.08f);
            yield return Tween.Move(view.transform, near + Vector3.down * 0.25f, Quaternion.Euler(70f, 0f, 30f), 0.4f);
            Destroy(view.gameObject);
        }

        /// <summary>칸이 꽉 찬 채 받은 아이템: 딜러 손에서 날아와 자리 옆 허공에 떠서 (바꿀지 고를 때까지) 기다린다.</summary>
        public IEnumerator PresentPendingItem(Seat seat, ItemType item, System.Action<ItemView> onCreated)
        {
            ItemView view = ItemView.Create(_objects, item, Tint);
            view.transform.SetPositionAndRotation(layout.Deck.position, Quaternion.identity);
            onCreated(view);
            Sound(a => a.PlayCandle());
            Vector3 hover = layout.GetItemPosition(seat, _items[(int)seat].Count) + Vector3.up * 0.07f;
            yield return Tween.Move(view.transform, hover, Quaternion.Euler(0f, 25f, 0f), cardFlightTime, 0.08f);
        }

        /// <summary>바꾸기: 가진 discard 하나가 테이블 아래로 떨어지고, 떠 있던 새 아이템이 그 자리에 놓인다.</summary>
        public IEnumerator SwapItem(Seat seat, ItemView incoming, ItemType discard)
        {
            List<ItemView> list = _items[(int)seat];
            int index = list.FindIndex(v => v != null && v.Item == discard);
            if (index >= 0)
            {
                ItemView old = list[index];
                incoming.Slot = old.Slot; // 버린 아이템의 칸에 그대로 놓는다
                list[index] = incoming;
                StartCoroutine(DropAndDestroy(old));
            }
            else
            {
                incoming.Slot = FreeSlot(seat);
                list.Add(incoming);
            }

            Sound(a => a.PlayCandle());
            yield return MoveToSlot(seat, incoming);
        }

        /// <summary>받지 않기: 떠 있던 새 아이템이 테이블 아래로 떨어져 사라진다.</summary>
        public IEnumerator DiscardPendingItem(ItemView view)
        {
            yield return DropAndDestroy(view);
        }

        private IEnumerator DropAndDestroy(ItemView view)
        {
            if (view == null)
            {
                yield break;
            }

            Vector3 position = view.transform.position;
            yield return Tween.Move(view.transform, position + Vector3.down * 0.3f, Quaternion.Euler(70f, 0f, 30f), 0.45f);
            if (view != null)
            {
                Destroy(view.gameObject);
            }
        }

        /// <summary>아이템 사용: 들어 올리며 사라지고, 종류에 맞는 빛이 번쩍인다 (각성제는 붉은 빛).</summary>
        public IEnumerator UseItem(Seat seat, ItemType item)
        {
            List<ItemView> list = _items[(int)seat];
            ItemView view = list.Find(v => v != null && v.Item == item);
            Vector3 position = view != null ? view.transform.position : layout.GetItemPosition(seat, 0);
            if (view != null)
            {
                list.Remove(view);
                StartCoroutine(Tween.Move(view.transform, position + Vector3.up * 0.12f, Quaternion.Euler(0f, 90f, 0f), 0.35f));
            }

            Sound(a => a.PlayItem(item));
            Color color = item == ItemType.Lighter ? new Color(1f, 0.75f, 0.35f) : item == ItemType.Cigarette ? new Color(1f, 0.45f, 0.15f) : new Color(1f, 0.12f, 0.08f);
            float intensity = item == ItemType.Stimulant ? 2.4f : 1.4f;
            Vector3 flashAt = item == ItemType.Stimulant ? layout.Community.position + Vector3.up * 0.4f : position + Vector3.up * 0.15f;
            yield return Flash(flashAt, color, intensity, item == ItemType.Stimulant ? 1.1f : 0.7f);
            if (view != null)
            {
                Destroy(view.gameObject);
            }

            // 남은 아이템은 움직이지 않는다 (예전에는 칸을 당기며 위로 들썩였다 — 플레이테스트 2차 의견)
        }

        /// <summary>장부와 맞춘다 (승부 시작·안전장치).</summary>
        public void SyncItems(ItemInventory inventory)
        {
            foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
            {
                List<ItemView> list = _items[(int)seat];
                foreach (ItemView view in list)
                {
                    if (view != null)
                    {
                        Destroy(view.gameObject);
                    }
                }

                list.Clear();
                if (inventory == null)
                {
                    continue;
                }

                foreach (ItemType item in inventory.Get(seat))
                {
                    list.Add(ItemView.Create(_objects, item, Tint));
                }

                for (int i = 0; i < list.Count; i++)
                {
                    list[i].Slot = i;
                    list[i].transform.SetPositionAndRotation(layout.GetItemPosition(seat, i), Quaternion.identity);
                }
            }
        }

        /// <summary>비어 있는 가장 앞 칸.</summary>
        private int FreeSlot(Seat seat)
        {
            List<ItemView> list = _items[(int)seat];
            for (int slot = 0; ; slot++)
            {
                if (!list.Exists(v => v != null && v.Slot == slot))
                {
                    return slot;
                }
            }
        }

        /// <summary>새로 놓는 아이템 하나만 제 칸으로 옮긴다 (다른 아이템은 그대로).</summary>
        private IEnumerator MoveToSlot(Seat seat, ItemView view)
        {
            yield return Tween.Move(view.transform, layout.GetItemPosition(seat, view.Slot), Quaternion.identity, cardFlightTime, 0.06f);
        }

        /// <summary>담배: 상대 카드 한 장이 잠깐 들려 주인공 쪽으로 앞면을 보인다 (주인공만 본다).</summary>
        public IEnumerator PeekHoleCard(Seat owner, int index, float hold)
        {
            CardView view = _hole[(int)owner, index];
            if (view == null)
            {
                yield break;
            }

            Transform slot = layout.GetCardSlot(owner, index);
            Vector3 restPosition = view.transform.position;
            Quaternion restRotation = view.transform.rotation;
            Quaternion tilted = slot.rotation * Quaternion.Euler(-55f, 0f, 0f);
            yield return view.MoveTo(restPosition + Vector3.up * 0.07f + Vector3.back * 0.03f, tilted, 0.3f, 0f);
            yield return new WaitForSeconds(hold);
            yield return view.MoveTo(restPosition, restRotation, 0.3f, 0f);
        }

        /// <summary>잠깐 번쩍이는 빛.</summary>
        public IEnumerator Flash(Vector3 position, Color color, float intensity, float duration)
        {
            _effectLight.transform.position = position;
            _effectLight.color = color;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = elapsed / duration;
                _effectLight.intensity = intensity * (k < 0.2f ? k / 0.2f : 1f - (k - 0.2f) / 0.8f);
                yield return null;
            }

            _effectLight.intensity = 0f;
        }

        private Material Tint(Color color, float smoothness)
        {
            if (!_tinted.TryGetValue(color, out Material material))
            {
                material = new Material(litMaterial != null ? litMaterial : waxMaterial) { name = "Item " + color };
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", smoothness);
                _tinted[color] = material;
            }

            return material;
        }

        // ------------------------------------------------------------------ 카드

        /// <summary>순서 정하기: 양쪽 앞에 한 장씩 놓고 앞면으로 뒤집는다.</summary>
        public IEnumerator ShowTurnOrderDraw(TurnOrderDraw draw)
        {
            CardView player = SpawnCard(draw.PlayerCard);
            CardView opponent = SpawnCard(draw.OpponentCard);
            yield return Tween.All(this,
                FlyTo(player, layout.GetDrawSlot(Seat.Player), false),
                FlyTo(opponent, layout.GetDrawSlot(Seat.Opponent), false));
            Sound(a => a.PlayFlip());
            yield return Tween.All(this, player.Flip(true, flipTime), opponent.Flip(true, flipTime));
        }

        public IEnumerator DealHoleCard(Seat seat, int index, Card card, bool faceUp)
        {
            CardView view = SpawnCard(card);
            _hole[(int)seat, index] = view;
            yield return FlyTo(view, layout.GetCardSlot(seat, index), faceUp);
        }

        /// <summary>공용 카드를 가운데에 놓고 뒤집는다.</summary>
        public IEnumerator RevealCommunity(Card card)
        {
            CardView view = SpawnCard(card);
            yield return FlyTo(view, layout.Community, false);
            Sound(a => a.PlayFlip());
            yield return view.Flip(true, flipTime);
        }

        /// <summary>
        /// 쇼다운: 이 자리의 비공개 카드를 앞면으로 뒤집는다.
        /// 상대 카드는 저해상도 화면에서도 숫자가 읽히도록 테이블 가운데 쪽으로 끌어와 뒤집는다.
        /// </summary>
        public IEnumerator RevealHoleCards(Seat seat)
        {
            var flips = new List<IEnumerator>();
            for (int i = 0; i < HandState.HoleCardCount; i++)
            {
                CardView view = _hole[(int)seat, i];
                if (view == null || view.IsFaceUp())
                {
                    continue;
                }

                Transform slot = layout.GetCardSlot(seat, i);
                Vector3 target = CardView.RestPosition(slot);
                Quaternion rotation = CardView.Orientation(slot.rotation, true);
                if (seat == Seat.Opponent)
                {
                    // 멀리 있는 상대 카드는 끌어와서 먼 쪽 모서리를 들어 세운다 (가까운 모서리는 테이블에 닿은 채)
                    target += Vector3.back * revealPull + Vector3.up * (Mathf.Sin(revealTilt * Mathf.Deg2Rad) * CardView.Height * 0.5f);
                    rotation = slot.rotation * Quaternion.Euler(-revealTilt, 0f, 0f);
                }

                flips.Add(view.MoveTo(target, rotation, flipTime + 0.1f, 0.06f));
            }

            if (flips.Count > 0)
            {
                Sound(a => a.PlayFlip());
            }

            yield return Tween.All(this, flips);
        }

        /// <summary>테이블의 카드를 모두 덱(딜러 손)으로 거둬들인다.</summary>
        public IEnumerator CollectCards()
        {
            var moves = new List<IEnumerator>();
            foreach (CardView view in _cards)
            {
                if (view != null)
                {
                    moves.Add(view.MoveTo(layout.Deck.position, CardView.Orientation(layout.Deck.rotation, false), cardFlightTime, 0.05f));
                }
            }

            yield return Tween.All(this, moves);
            DestroyCards();
        }

        public void DestroyCards()
        {
            foreach (CardView view in _cards)
            {
                if (view != null)
                {
                    Destroy(view.gameObject);
                }
            }

            _cards.Clear();
            System.Array.Clear(_hole, 0, _hole.Length);
        }

        private CardView SpawnCard(Card card)
        {
            CardView view = CardView.Create(_objects, card, GetFaceMaterial(card), GetBackMaterial(), cardEdgeMaterial);
            view.transform.SetPositionAndRotation(layout.Deck.position, CardView.Orientation(layout.Deck.rotation, false));
            _cards.Add(view);
            return view;
        }

        private IEnumerator FlyTo(CardView view, Transform slot, bool faceUp)
        {
            Sound(a => a.PlayCard());
            return view.MoveTo(CardView.RestPosition(slot), CardView.Orientation(slot.rotation, faceUp), cardFlightTime, 0.08f);
        }

        private void Sound(System.Action<AudioDirector> play)
        {
            if (audioDirector != null)
            {
                play(audioDirector);
            }
        }

        private Material GetFaceMaterial(Card card)
        {
            if (!_faceMaterials.TryGetValue(card.Id, out Material material))
            {
                material = CreateCardMaterial(cardArt != null ? cardArt.GetFace(card) : PixelArt.GetRuntimeFace(card), "Face " + card);
                _faceMaterials[card.Id] = material;
            }

            return material;
        }

        private Material GetBackMaterial()
        {
            if (_backMaterial == null)
            {
                _backMaterial = CreateCardMaterial(cardArt != null ? cardArt.Back : PixelArt.GetRuntimeBack(), "Back");
            }

            return _backMaterial;
        }

        private Material CreateCardMaterial(Texture2D texture, string name)
        {
            var material = new Material(cardFaceMaterial) { name = name };
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_EmissionMap", texture);
            return material;
        }

        // ------------------------------------------------------------------ 촛불 (목숨)

        /// <summary>승부 시작: 양쪽 줄에 촛불을 새로 놓는다 (모두 켜진 채).</summary>
        public void SetupCandles(int playerCount, int opponentCount)
        {
            DestroyCandles();
            for (int i = 0; i < playerCount; i++)
            {
                _candles[(int)Seat.Player].Add(CandleView.Create(_objects, waxMaterial, flameMaterial));
            }

            for (int i = 0; i < opponentCount; i++)
            {
                _candles[(int)Seat.Opponent].Add(CandleView.Create(_objects, waxMaterial, flameMaterial));
            }

            SnapCandles();
        }

        /// <summary>총에 맞았다: 켜져 있는 마지막 촛불이 꺼지고 연기가 피어오른다 (꺼진 촛불은 자리에 남는다).</summary>
        public IEnumerator ExtinguishCandle(Seat seat)
        {
            List<CandleView> row = _candles[(int)seat];
            for (int i = row.Count - 1; i >= 0; i--)
            {
                if (row[i] != null && row[i].Lit)
                {
                    row[i].Extinguish(_smoke);
                    break;
                }
            }

            Sound(a => a.PlayExtinguish());
            DipLamp(0.25f);
            UpdateGlow();
            yield return new WaitForSeconds(0.75f);
        }

        /// <summary>라이터: 꺼진 촛불 하나에 다시 불이 붙는다.</summary>
        public IEnumerator RelightCandle(Seat seat)
        {
            List<CandleView> row = _candles[(int)seat];
            CandleView target = row.Find(c => c != null && !c.Lit);
            if (target == null)
            {
                yield break;
            }

            target.Relight();
            Sound(a => a.PlayRelight());
            UpdateGlow();
            yield return Flash(target.FlamePosition + Vector3.up * 0.05f, new Color(1f, 0.75f, 0.35f), 1.6f, 0.8f);
        }

        /// <summary>장부와 켜진 개수를 맞춘다 (연출과 규칙이 어긋나지 않게 하는 안전장치).</summary>
        public void SyncCandles(CandleLedger ledger)
        {
            bool changed = false;
            foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
            {
                List<CandleView> row = _candles[(int)seat];
                changed |= Resize(row, ledger.GetStarting(seat), () => CandleView.Create(_objects, waxMaterial, flameMaterial));
                int lit = ledger.Get(seat);
                for (int i = 0; i < row.Count; i++)
                {
                    bool shouldLight = i < lit;
                    if (row[i].Lit != shouldLight)
                    {
                        row[i].SetLit(shouldLight);
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                Debug.LogError("[TableView] 촛불이 장부(CandleLedger)와 달라 바로잡았다. 연출 버그.");
                SnapCandles();
            }
        }

        public void DestroyCandles()
        {
            foreach (List<CandleView> row in _candles)
            {
                DestroyAll(row);
            }

            UpdateGlow();
        }

        private void SnapCandles()
        {
            foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
            {
                List<CandleView> row = _candles[(int)seat];
                for (int i = 0; i < row.Count; i++)
                {
                    row[i].transform.SetPositionAndRotation(layout.GetCandlePosition(seat, i), Quaternion.identity);
                }
            }

            UpdateGlow();
        }

        // ------------------------------------------------------------------ 총알 (판돈)

        /// <summary>승부 시작: 양쪽 앞에 총알을 세워 둔다.</summary>
        public void SetupBullets(int playerCount, int opponentCount)
        {
            DestroyBullets();
            for (int i = 0; i < playerCount; i++)
            {
                _bullets[(int)Seat.Player].Add(BulletView.Create(_objects, Tint));
            }

            for (int i = 0; i < opponentCount; i++)
            {
                _bullets[(int)Seat.Opponent].Add(BulletView.Create(_objects, Tint));
            }

            SnapBullets();
        }

        /// <summary>베팅: 이 자리의 총알 count발이 판돈 자리로 눕혀 옮겨진다.</summary>
        public IEnumerator BetBullets(Seat seat, int count)
        {
            List<BulletView> row = _bullets[(int)seat];
            for (int i = 0; i < count && row.Count > 0; i++)
            {
                BulletView bullet = row[row.Count - 1];
                row.RemoveAt(row.Count - 1);
                bullet.Origin = seat;
                _pot.Add(bullet);
            }

            Sound(a => a.PlayBulletClink());
            yield return AnimateBullets();
        }

        /// <summary>판돈의 총알 전부를 이긴 쪽 앞으로 옮긴다.</summary>
        public IEnumerator AwardPot(Seat winner)
        {
            foreach (BulletView bullet in _pot)
            {
                bullet.Origin = null;
            }

            _bullets[(int)winner].AddRange(_pot);
            _pot.Clear();
            Sound(a => a.PlayBulletClink());
            yield return AnimateBullets();
        }

        /// <summary>무승부: 각자 건 총알을 돌려받는다.</summary>
        public IEnumerator ReturnPot()
        {
            foreach (BulletView bullet in _pot)
            {
                Seat origin = bullet.Origin ?? Seat.Player;
                bullet.Origin = null;
                _bullets[(int)origin].Add(bullet);
            }

            _pot.Clear();
            yield return AnimateBullets();
        }

        /// <summary>판 종료: 사신이 양쪽에 새 총알을 밀어 준다 (덱 자리에서 날아온다).</summary>
        public IEnumerator GrantBullets(int playerCount, int opponentCount)
        {
            foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
            {
                int count = seat == Seat.Player ? playerCount : opponentCount;
                for (int i = 0; i < count; i++)
                {
                    BulletView bullet = BulletView.Create(_objects, Tint);
                    bullet.transform.SetPositionAndRotation(layout.Deck.position, BulletView.LyingRotation(0f));
                    _bullets[(int)seat].Add(bullet);
                }
            }

            Sound(a => a.PlayBulletClink());
            yield return AnimateBullets();
        }

        /// <summary>장전: 쏘는 쪽 앞의 총알이 한 발씩 날아가 리볼버의 약실(chambers의 true 자리)에 들어간다.</summary>
        public IEnumerator LoadRevolver(Seat shooter, IReadOnlyList<bool> chambers)
        {
            List<BulletView> row = _bullets[(int)shooter];
            for (int chamber = 0; chamber < chambers.Count; chamber++)
            {
                if (!chambers[chamber])
                {
                    continue;
                }

                if (row.Count > 0)
                {
                    BulletView bullet = row[row.Count - 1];
                    row.RemoveAt(row.Count - 1);
                    Vector3 target = _revolver.GetChamberPosition(chamber);
                    yield return Tween.Move(bullet.transform, target, _revolver.Drum.rotation * Quaternion.Euler(90f, 0f, 0f), 0.26f, 0.05f);
                    Destroy(bullet.gameObject);
                }

                _revolver.ShowRound(chamber);
                Sound(a => a.PlayBulletLoad());
                yield return new WaitForSeconds(0.12f);
            }
        }

        /// <summary>장부와 개수가 다르면 바로잡는다 (안전장치).</summary>
        public void SyncBullets(BulletLedger ledger)
        {
            bool changed = Resize(_bullets[(int)Seat.Player], ledger.Get(Seat.Player), () => BulletView.Create(_objects, Tint));
            changed |= Resize(_bullets[(int)Seat.Opponent], ledger.Get(Seat.Opponent), () => BulletView.Create(_objects, Tint));
            changed |= Resize(_pot, ledger.Pot, () => BulletView.Create(_objects, Tint));
            if (changed)
            {
                Debug.LogError("[TableView] 총알 개수가 장부(BulletLedger)와 달라 바로잡았다. 연출 버그.");
                SnapBullets();
            }
        }

        public void DestroyBullets()
        {
            DestroyAll(_bullets[0]);
            DestroyAll(_bullets[1]);
            DestroyAll(_pot);
            UpdateGlow();
        }

        private IEnumerator AnimateBullets()
        {
            var moves = new List<IEnumerator>();
            ForEachBulletTarget((bullet, position, rotation) =>
            {
                if ((bullet.transform.position - position).sqrMagnitude > 0.000001f)
                {
                    moves.Add(Tween.Move(bullet.transform, position, rotation, bulletMoveTime, 0.04f));
                }
            });
            UpdateGlow();
            yield return Tween.All(this, moves);
        }

        private void SnapBullets()
        {
            ForEachBulletTarget((bullet, position, rotation) => bullet.transform.SetPositionAndRotation(position, rotation));
            UpdateGlow();
        }

        private void ForEachBulletTarget(System.Action<BulletView, Vector3, Quaternion> action)
        {
            foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
            {
                List<BulletView> row = _bullets[(int)seat];
                for (int i = 0; i < row.Count; i++)
                {
                    action(row[i], layout.GetBulletPosition(seat, i), Quaternion.identity);
                }
            }

            for (int i = 0; i < _pot.Count; i++)
            {
                action(_pot[i], layout.GetPotPosition(i, _pot.Count), BulletView.LyingRotation(90f + (i * 37 % 11 - 5)));
            }
        }

        // ------------------------------------------------------------------ 공통

        private bool Resize<T>(List<T> list, int target, System.Func<T> create) where T : Component
        {
            bool changed = false;
            while (list.Count < target)
            {
                list.Add(create());
                changed = true;
            }

            while (list.Count > target)
            {
                Destroy(list[list.Count - 1].gameObject);
                list.RemoveAt(list.Count - 1);
                changed = true;
            }

            return changed;
        }

        /// <summary>켜진 촛불이 적을수록 그 자리 주변이 어두워진다. 주인공 촛불이 적으면 테이블 조명도 어두워진다 (CLAUDE.md 6-2).</summary>
        private void UpdateGlow()
        {
            int mine = GetLitCandleCount(Seat.Player);
            SetGlow(playerGlow, mine);
            SetGlow(opponentGlow, GetLitCandleCount(Seat.Opponent));
            if (potGlow != null)
            {
                potGlow.intensity = _pot.Count > 0 ? glowBase + 0.015f * _pot.Count : 0f;
            }

            if (lamp != null)
            {
                int starting = Mathf.Max(1, _candles[(int)Seat.Player].Count);
                lamp.Dimming = _atmosphere * (0.65f + 0.35f * Mathf.Clamp01(mine / (float)starting));
            }
        }

        private void SetGlow(Light light, int count)
        {
            if (light != null)
            {
                light.intensity = count > 0 ? glowBase + glowPerCandle * count : 0f;
            }
        }

        private static void DestroyAll<T>(List<T> list) where T : Component
        {
            foreach (T item in list)
            {
                if (item != null)
                {
                    Destroy(item.gameObject);
                }
            }

            list.Clear();
        }
    }
}
