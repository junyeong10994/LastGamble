using LastGamble.Presentation;
using LastGamble.UI;
using UnityEngine;
using UnityEngine.UI;
using static LastGamble.EditorTools.BuildUtil;

namespace LastGamble.EditorTools
{
    /// <summary>타이틀·게임 씬이 함께 쓰는 메뉴 창 (설정, 게임 설명, 캐릭터 소개).</summary>
    internal static class MenuPanelBuilder
    {
        private static readonly Color PanelColor = new Color(0.02f, 0.015f, 0.015f, 0.94f);

        /// <summary>설정 창: 전체 음량 / 배경음 / 효과음 슬라이더.</summary>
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

        /// <summary>게임 설명 창 (여러 쪽).</summary>
        public static GuidePanel BuildGuidePanel(Transform ui, TextAsset guide)
        {
            RectTransform host = Stretch("GuidePanel", ui);
            var panel = host.gameObject.AddComponent<GuidePanel>();
            Image dim = StretchPanel("Root", host, PanelColor);
            Label("Header", dim.transform, "게임 설명", 30, TextAnchor.MiddleCenter, DimTextColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 420f), new Vector2(800f, 44f));
            Text title = Label("PageTitle", dim.transform, string.Empty, 48, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 350f), new Vector2(1400f, 70f));
            Text body = Label("Body", dim.transform, string.Empty, 31, TextAnchor.UpperLeft, TextColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1320f, 560f));
            body.lineSpacing = 1.35f;
            Text page = Label("Page", dim.transform, string.Empty, 26, TextAnchor.MiddleCenter, DimTextColor, new Vector2(0.5f, 0.5f), new Vector2(0f, -330f), new Vector2(400f, 40f));
            Button previous = Button("Previous", dim.transform, "◀ 이전", new Vector2(0.5f, 0.5f), new Vector2(-360f, -410f), new Vector2(260f, 72f), out _, 28);
            Button next = Button("Next", dim.transform, "다음 ▶", new Vector2(0.5f, 0.5f), new Vector2(360f, -410f), new Vector2(260f, 72f), out _, 28);
            Button close = Button("Close", dim.transform, "닫기", new Vector2(0.5f, 0.5f), new Vector2(0f, -410f), new Vector2(260f, 72f), out _, 28);

            Wire(panel, "root", dim.gameObject);
            Wire(panel, "guideText", guide);
            Wire(panel, "titleText", title);
            Wire(panel, "bodyText", body);
            Wire(panel, "pageText", page);
            Wire(panel, "previousButton", previous);
            Wire(panel, "nextButton", next);
            Wire(panel, "closeButton", close);
            dim.gameObject.SetActive(false);
            return panel;
        }

        /// <summary>캐릭터 소개 창: 왼쪽 목록, 가운데 인물 사진, 오른쪽 사연.</summary>
        public static ProfileUI BuildProfilePanel(Transform ui, PortraitStudio studio, out RawImage portrait)
        {
            RectTransform host = Stretch("ProfileUI", ui);
            var profileUI = host.gameObject.AddComponent<ProfileUI>();
            Image dim = StretchPanel("Root", host, PanelColor);
            Label("Title", dim.transform, "캐릭터 소개", 44, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 440f), new Vector2(1000f, 70f));
            var buttons = new Object[5];
            var labels = new Object[5];
            for (int i = 0; i < 5; i++)
            {
                buttons[i] = Button("Entry" + i, dim.transform, "???", new Vector2(0.5f, 0.5f), new Vector2(-700f, 230f - i * 100f), new Vector2(320f, 80f), out Text label, 28);
                labels[i] = label;
            }

            // 인물 사진 (테두리 + 저해상도 렌더)
            Image frame = Panel("PortraitFrame", dim.transform, new Color(0.42f, 0.34f, 0.26f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-230f, 30f), new Vector2(436f, 541f));
            Panel("PortraitBack", frame.transform, new Color(0.03f, 0.025f, 0.025f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 525f));
            RectTransform portraitRect = Rect("Portrait", frame.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 525f));
            portrait = portraitRect.gameObject.AddComponent<RawImage>();
            portrait.raycastTarget = false;

            Text name = Label("Name", dim.transform, string.Empty, 36, TextAnchor.UpperLeft, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(330f, 250f), new Vector2(620f, 60f));
            Text story = Label("Story", dim.transform, string.Empty, 29, TextAnchor.UpperLeft, TextColor, new Vector2(0.5f, 0.5f), new Vector2(330f, 10f), new Vector2(620f, 400f));
            story.lineSpacing = 1.3f;
            Button close = Button("Close", dim.transform, "돌아가기", new Vector2(0.5f, 0.5f), new Vector2(0f, -420f), new Vector2(320f, 76f), out Text closeLabel, 30);
            Wire(profileUI, "root", dim.gameObject);
            WireArray(profileUI, "entryButtons", buttons);
            WireArray(profileUI, "entryLabels", labels);
            Wire(profileUI, "nameText", name);
            Wire(profileUI, "storyText", story);
            Wire(profileUI, "closeButton", close);
            Wire(profileUI, "closeLabel", closeLabel);
            if (studio != null)
            {
                Wire(profileUI, "portrait", studio);
            }

            dim.gameObject.SetActive(false);
            return profileUI;
        }

        /// <summary>"이름 [슬라이더] 100%" 한 줄.</summary>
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
