using System;
using UnityEngine;

namespace LastGamble.UI
{
    /// <summary>
    /// 한국어가 들어 있는 OS 글꼴을 찾아 UI 글꼴로 쓴다 (Windows: 맑은 고딕).
    /// 프로젝트에 별도 글꼴 파일을 넣지 않아도 한글이 깨지지 않게 하기 위함이다.
    /// </summary>
    public static class UIFonts
    {
        private static readonly string[] Candidates =
        {
            "Malgun Gothic", "맑은 고딕", "NanumGothic", "나눔고딕", "Gulim", "굴림", "Dotum", "돋움", "Apple SD Gothic Neo",
        };

        private static Font s_korean;

        public static Font Korean
        {
            get
            {
                if (s_korean == null)
                {
                    s_korean = Create();
                }

                return s_korean;
            }
        }

        public static Font Builtin => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        private static Font Create()
        {
            try
            {
                string[] installed = Font.GetOSInstalledFontNames();
                foreach (string candidate in Candidates)
                {
                    if (Array.IndexOf(installed, candidate) >= 0)
                    {
                        Font font = Font.CreateDynamicFontFromOSFont(candidate, 32);
                        if (font != null)
                        {
                            return font;
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("한국어 OS 글꼴을 불러오지 못했다: " + exception.Message);
            }

            return Builtin;
        }
    }
}
