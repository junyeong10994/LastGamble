using LastGamble.Core;
using LastGamble.Data;
using LastGamble.Presentation;
using LastGamble.UI;
using UnityEngine;
using UnityEngine.UI;
using static LastGamble.EditorTools.BuildUtil;

namespace LastGamble.EditorTools
{
    internal static class MenuPanelBuilder
    {
        private static readonly Color PanelColor = new Color(0.02f, 0.015f, 0.015f, 0.94f);

        public static SettingsPanel BuildSettingsPanel(Transform ui, AudioDirector audioDirector)
        {
            RectTransform host = Stretch("SettingsPanel", ui);
            var panel = host.gameObject.AddComponent<SettingsPanel>();
            Image dim = StretchPanel("Root", host, PanelColor);
            Label("Title", dim.transform, "설정", 48, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(800f, 70f));
            Label("Section", dim.transform, "소리", 30, TextAnchor.MiddleLeft, DimTextColor, new Vector2(0.5f, 0.5f), new Vector2(-120f, 200f), new Vector2(760f, 44f));

            Slider master = SliderRow(dim.transform, "Master", "전체 음량", 120f, out Text masterValue);
            Slider music = SliderRow(dim.transform, "Music", "배경음", 20f, out Text musicValue);
            Label("MusicHint", dim.transform, "앰비언트 드론 · 심전도 · 심장 소리", 20, TextAnchor.MiddleLeft, DimTextColor, new Vector2(0.5f, 0.5f), new Vector2(-40f, -22f), new Vector2(600f, 28f));
            Slider sfx = SliderRow(dim.transform, "Sfx", "효과음", -80f, out Text sfxValue);
            Label("SfxHint", dim.transform, "카드 · 촛불 · 아이템 · 사신 목소리", 20, TextAnchor.MiddleLeft, DimTextColor, new Vector2(0.5f, 0.5f), new Vector2(-40f, -122f), new Vector2(600f, 28f));
            Button close = Button("Close", dim.transform, "닫기", new Vector2(0.5f, 0.5f), new Vector2(0f, -280f), new Vector2(300f, 72f), out _, 30);

            Wire(panel, "root", dim.gameObject);
            Wire(panel, "masterSlider", master);
            Wire(panel, "musicSlider", music);
            Wire(panel, "sfxSlider", sfx);
            Wire(panel, "masterValue", masterValue);
            Wire(panel, "musicValue", musicValue);
            Wire(panel, "sfxValue", sfxValue);
            Wire(panel, "closeButton", close);
            if (audioDirector != null)
            {
                Wire(panel, "audioDirector", audioDirector);
            }

            dim.gameObject.SetActive(false);
            return panel;
        }

        public static GuidePanel BuildGuidePanel(Transform ui, TextAsset guide, CardArt cardArt)
        {
            RectTransform host = Stretch("GuidePanel", ui);
            var panel = host.gameObject.AddComponent<GuidePanel>();
            Image dim = StretchPanel("Root", host, PanelColor);
            Label("Header", dim.transform, "게임 설명", 30, TextAnchor.MiddleCenter, DimTextColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 420f), new Vector2(800f, 44f));
            Text title = Label("PageTitle", dim.transform, string.Empty, 48, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 350f), new Vector2(1400f, 70f));
            Text body = Label("Body", dim.transform, string.Empty, 28, TextAnchor.UpperLeft, TextColor, new Vector2(0.5f, 0.5f), new Vector2(0f, -176f), new Vector2(1360f, 236f));
            body.lineSpacing = 1.25f;
            Text page = Label("Page", dim.transform, string.Empty, 26, TextAnchor.MiddleCenter, DimTextColor, new Vector2(0.5f, 0.5f), new Vector2(0f, -330f), new Vector2(400f, 40f));
            Button previous = Button("Previous", dim.transform, "◀ 이전", new Vector2(0.5f, 0.5f), new Vector2(-360f, -410f), new Vector2(260f, 72f), out _, 28);
            Button next = Button("Next", dim.transform, "다음 ▶", new Vector2(0.5f, 0.5f), new Vector2(360f, -410f), new Vector2(260f, 72f), out _, 28);
            Button close = Button("Close", dim.transform, "닫기", new Vector2(0.5f, 0.5f), new Vector2(0f, -410f), new Vector2(260f, 72f), out _, 28);

            Wire(panel, "root", dim.gameObject);
            var flowCards = Stretch("FlowCards", dim.transform);
            GuideCards(flowCards, cardArt, new Vector2(-180f, 125f), "내 카드 2장", 88f, Card.White(4), Card.Black(5));
            GuideCards(flowCards, cardArt, new Vector2(170f, 125f), "공용 카드 1장", 88f, Card.White(6));

            var rankCards = Stretch("RankCards", dim.transform);
            GuideCards(rankCards, cardArt, new Vector2(-435f, 208f), "1. 사신의 패 · 같은 숫자", 61f, Card.White(7), Card.Black(7), Card.Reaper());
            GuideCards(rankCards, cardArt, new Vector2(0f, 208f), "2. 촛불 행렬 · 같은 색의 연속 숫자", 61f, Card.White(4), Card.White(5), Card.White(6));
            GuideCards(rankCards, cardArt, new Vector2(435f, 208f), "3. 행렬 · 연속 숫자", 61f, Card.White(4), Card.Black(5), Card.White(6));
            GuideCards(rankCards, cardArt, new Vector2(-435f, 50f), "4. 동색 · 같은 색", 61f, Card.White(1), Card.White(3), Card.White(8));
            GuideCards(rankCards, cardArt, new Vector2(0f, 50f), "5. 쌍 · 같은 숫자 2장", 61f, Card.White(7), Card.Black(7), Card.White(2));
            GuideCards(rankCards, cardArt, new Vector2(435f, 50f), "6. 없음", 61f, Card.White(9), Card.White(10), Card.Black(1));

            var exampleCards = Stretch("ExampleCards", dim.transform);
            GuideCards(exampleCards, cardArt, new Vector2(-255f, 125f), "상대 · 동색 (합 9)", 88f, Card.White(1), Card.White(3), Card.White(5));
            GuideCards(exampleCards, cardArt, new Vector2(255f, 125f), "나 · 없음 (합 15)", 88f, Card.Black(3), Card.Black(7), Card.White(5));

            Wire(panel, "guideText", guide);
            WireArray(panel, "pageIllustrations", flowCards.gameObject, rankCards.gameObject, exampleCards.gameObject);
            Wire(panel, "titleText", title);
            Wire(panel, "bodyText", body);
            Wire(panel, "pageText", page);
            Wire(panel, "previousButton", previous);
            Wire(panel, "nextButton", next);
            Wire(panel, "closeButton", close);
            dim.gameObject.SetActive(false);
            return panel;
        }

        private static void GuideCards(Transform parent, CardArt art, Vector2 position, string caption, float width, params Card[] cards)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            float height = width * 72f / 52f;
            Label("Caption", parent, caption, 25, TextAnchor.MiddleCenter, AccentColor, center,
                position + Vector2.up * (height / 2f + 24f), new Vector2(410f, 38f));
            for (int i = 0; i < cards.Length; i++)
            {
                float offset = (i - (cards.Length - 1) / 2f) * (width + 13f);
                RectTransform rect = Rect("Card" + i, parent, center, position + Vector2.right * offset, new Vector2(width, height));
                var image = rect.gameObject.AddComponent<RawImage>();
                image.texture = art.GetFace(cards[i]);
                image.raycastTarget = false;
            }
        }

        private static Slider SliderRow(Transform parent, string name, string label, float y, out Text valueText)
        {
            Label(name + "Label", parent, label, 32, TextAnchor.MiddleLeft, TextColor, new Vector2(0.5f, 0.5f), new Vector2(-330f, y), new Vector2(240f, 50f));
            valueText = Label(name + "Value", parent, "100%", 30, TextAnchor.MiddleRight, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(400f, y), new Vector2(140f, 50f));

            RectTransform rect = Rect(name + "Slider", parent, new Vector2(0.5f, 0.5f), new Vector2(60f, y), new Vector2(520f, 40f));
            var slider = rect.gameObject.AddComponent<Slider>();
            Image background = StretchPanel("Background", rect, new Color(0.12f, 0.1f, 0.09f, 1f));
            RectTransform backgroundRect = background.rectTransform;
            backgroundRect.anchorMin = new Vector2(0f, 0.35f);
            backgroundRect.anchorMax = new Vector2(1f, 0.65f);

            RectTransform fillArea = Rect("FillArea", rect, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f));
            Image fill = StretchPanel("Fill", fillArea, new Color(0.72f, 0.5f, 0.28f, 1f));
            fill.rectTransform.sizeDelta = Vector2.zero;

            RectTransform handleArea = Rect("HandleArea", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f));
            RectTransform handleRect = Rect("Handle", handleArea, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 8f));
            var handle = handleRect.gameObject.AddComponent<Image>();
            handle.color = new Color(0.92f, 0.86f, 0.76f, 1f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handleRect;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            Navigation navigation = slider.navigation;
            navigation.mode = Navigation.Mode.None;
            slider.navigation = navigation;
            return slider;
        }
    }
}
