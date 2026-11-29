using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastGamble.Data
{
    /// <summary>
    /// 대사·자막 텍스트 데이터 (Assets/Data/Story/*.txt). 코드를 고치지 않고 문구를 바꿀 수 있게 분리한다 (CLAUDE.md 2장, 6-6).
    /// 형식: 한 줄에 "키 = 문장 | 문장 | ..." ('|'로 여러 후보), '#'으로 시작하는 줄은 주석.
    /// 같은 키를 여러 줄 쓰면 순서대로 이어 붙는다 (자막 여러 줄).
    /// </summary>
    public sealed class StoryText
    {
        private readonly Dictionary<string, List<string>> _entries = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        public static StoryText Parse(string content)
        {
            var story = new StoryText();
            if (string.IsNullOrEmpty(content))
            {
                return story;
            }

            foreach (string rawLine in content.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                int equals = line.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, equals).Trim();
                if (!story._entries.TryGetValue(key, out List<string> values))
                {
                    values = new List<string>();
                    story._entries[key] = values;
                }

                foreach (string part in line.Substring(equals + 1).Split('|'))
                {
                    string value = part.Trim().Replace("\\n", "\n");
                    if (value.Length > 0)
                    {
                        values.Add(value);
                    }
                }
            }

            return story;
        }

        public static StoryText From(TextAsset asset)
        {
            return Parse(asset != null ? asset.text : null);
        }

        public bool Has(string key)
        {
            return _entries.ContainsKey(key);
        }

        /// <summary>키의 모든 문장 (순서대로).</summary>
        public IReadOnlyList<string> GetAll(string key)
        {
            return _entries.TryGetValue(key, out List<string> values) ? values : (IReadOnlyList<string>)Array.Empty<string>();
        }

        /// <summary>키의 후보 중 하나를 무작위로. 없으면 fallback.</summary>
        public string GetRandom(string key, string fallback)
        {
            if (_entries.TryGetValue(key, out List<string> values) && values.Count > 0)
            {
                return values[UnityEngine.Random.Range(0, values.Count)];
            }

            return fallback;
        }

        public string Get(string key, string fallback)
        {
            if (_entries.TryGetValue(key, out List<string> values) && values.Count > 0)
            {
                return values[0];
            }

            return fallback;
        }
    }
}
