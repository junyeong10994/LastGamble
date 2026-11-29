using LastGamble.Data;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 타이틀 "캐릭터 소개"의 인물 사진: 화면 밖 어두운 곳에 앉혀 둔 인물 모델을 카메라로 찍어 저해상도 그림으로 보여 준다.
    /// 아직 열리지 않은 인물은 조명을 끄고 붉은 테두리 빛만 남겨 검은 실루엣으로 보인다.
    /// </summary>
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

        /// <summary>인물 하나를 보여 준다. unlocked가 false면 검은 실루엣.</summary>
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
