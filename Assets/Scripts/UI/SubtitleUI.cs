using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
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

        public void SayAsync(string line, float hold = 2.2f)
        {
            if (_running != null)
            {
                StopCoroutine(_running);
            }

            _running = StartCoroutine(Say(line, hold));
        }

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
