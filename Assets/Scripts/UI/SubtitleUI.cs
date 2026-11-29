using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>사신 대사·자막 (음성 없음, CLAUDE.md 6-5).</summary>
    public sealed class SubtitleUI : MonoBehaviour
    {
        [SerializeField] private Text text;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private float fadeTime = 0.25f;

        private Coroutine _running;

        private void Awake()
        {
            HideImmediate();
        }

        /// <summary>대사를 띄우고 hold초 뒤 사라진다. 끝날 때까지 기다리려면 yield return.</summary>
        public IEnumerator Say(string line, float hold = 2.2f)
        {
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            text.text = line;
            yield return Fade(1f);
            yield return new WaitForSeconds(hold);
            yield return Fade(0f);
        }

        /// <summary>기다리지 않고 대사를 띄운다.</summary>
        public void SayAsync(string line, float hold = 2.2f)
        {
            if (_running != null)
            {
                StopCoroutine(_running);
            }

            _running = StartCoroutine(Say(line, hold));
        }

        /// <summary>사라지지 않고 계속 띄워 둔다.</summary>
        public void ShowStatic(string line)
        {
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            text.text = line;
            group.alpha = 1f;
        }

        /// <summary>글자색 (엔딩의 흰 화면 위에서는 어둡게).</summary>
        public void SetTextColor(Color color)
        {
            text.color = color;
        }

        public void HideImmediate()
        {
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            group.alpha = 0f;
        }

        private IEnumerator Fade(float target)
        {
            float start = group.alpha;
            float elapsed = 0f;
            while (elapsed < fadeTime)
            {
                elapsed += Time.deltaTime;
                group.alpha = Mathf.Lerp(start, target, elapsed / fadeTime);
                yield return null;
            }

            group.alpha = target;
        }
    }
}
