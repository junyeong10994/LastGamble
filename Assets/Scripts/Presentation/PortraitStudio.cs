using LastGamble.Data;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.Presentation
{
    public sealed class PortraitStudio : MonoBehaviour
    {
        [SerializeField] private Camera portraitCamera;
        [SerializeField] private RawImage output;
        [SerializeField] private Light keyLight;
        [SerializeField] private Light rimLight;
        [SerializeField] private CharacterId[] ids;
        [SerializeField] private GameObject[] models;
        [SerializeField] private int height = 320;

        private RenderTexture _texture;

        private void Awake()
        {
            _texture = new RenderTexture(Mathf.RoundToInt(height * 0.8f), height, 24, RenderTextureFormat.ARGB32)
            {
                name = "Portrait",
                filterMode = FilterMode.Point,
                antiAliasing = 1,
            };
            _texture.Create();
            portraitCamera.targetTexture = _texture;
            portraitCamera.enabled = false;
            if (output != null)
            {
                output.texture = _texture;
            }

            Hide();
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
            }
        }

        public void Show(CharacterId id, bool unlocked)
        {
            for (int i = 0; i < models.Length; i++)
            {
                if (models[i] != null)
                {
                    models[i].SetActive(ids[i] == id);
                }
            }

            keyLight.enabled = unlocked;
            if (rimLight != null)
            {
                rimLight.intensity = unlocked ? 0.6f : 1.6f;
            }

            portraitCamera.enabled = true;
            if (output != null)
            {
                output.enabled = true;
                output.color = Color.white;
            }
        }

        public void Hide()
        {
            foreach (GameObject model in models)
            {
                if (model != null)
                {
                    model.SetActive(false);
                }
            }

            if (portraitCamera != null)
            {
                portraitCamera.enabled = false;
            }
        }
    }
}
