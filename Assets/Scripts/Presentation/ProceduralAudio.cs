using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 효과음을 코드로 합성한다 (외부 오디오 파일 없음). 로파이 분위기에 맞게 단순한 사인파·잡음·포락선으로 만든다.
    /// 나중에 실제 녹음 파일로 바꾸려면 AudioDirector의 클립만 교체하면 된다.
    /// </summary>
    public static class ProceduralAudio
    {
        public const int SampleRate = 22050;

        /// <summary>낮게 웅웅거리는 앰비언트 드론 (8초 반복, 이음매 없음).</summary>
        public static AudioClip Drone(int seed)
        {
            const float length = 8f;
            int count = (int)(SampleRate * length);
            var data = new float[count];
            var random = new System.Random(seed);
            float noise = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // 8초 동안 정수 번 진동하는 주파수만 써서 반복 이음매가 튀지 않게 한다
                float s = 0.5f * Sin(55f, t) + 0.3f * Sin(55.375f, t) + 0.22f * Sin(82.5f, t) + 0.12f * Sin(110.25f, t);
                s *= 0.65f + 0.35f * Sin(0.125f, t);
                noise += ((float)random.NextDouble() * 2f - 1f - noise) * 0.02f;
                s += noise * 0.9f;
                data[i] = s;
            }

            float fade = SampleRate * 0.05f;
            for (int i = 0; i < fade; i++)
            {
                float k = i / fade;
                data[i] *= Mathf.Lerp(0.85f, 1f, k);
                data[count - 1 - i] *= Mathf.Lerp(0.85f, 1f, k);
            }

            return Create("Drone", Normalize(data, 0.7f));
        }

        /// <summary>짧은 잡음 터짐 (카드, 촛불 꺼짐 등). lowpass가 작을수록 둔한 소리.</summary>
        public static AudioClip NoiseBurst(string name, int seed, float duration, float decay, float lowpass, float gain)
        {
            int count = (int)(SampleRate * duration);
            var data = new float[count];
            var random = new System.Random(seed);
            float filtered = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)random.NextDouble() * 2f - 1f;
                filtered += (white - filtered) * lowpass;
                float attack = Mathf.Clamp01(t / 0.004f);
                data[i] = filtered * attack * Mathf.Exp(-t * decay);
            }

            return Create(name, Normalize(data, gain));
        }

        /// <summary>부드러운 사인 톤 (심전도 "삐", 촛불 놓는 소리).</summary>
        public static AudioClip Tone(string name, float frequency, float duration, float attack, float release, float gain)
        {
            int count = (int)(SampleRate * duration);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float envelope = Mathf.Clamp01(t / attack) * Mathf.Clamp01((duration - t) / release);
                data[i] = (Sin(frequency, t) + 0.15f * Sin(frequency * 2f, t)) * envelope;
            }

            return Create(name, Normalize(data, gain));
        }

        /// <summary>떨어지는 음높이의 둔탁한 "톡" (촛불·아이템을 내려놓는 소리).</summary>
        public static AudioClip Thump(string name, float startFrequency, float endFrequency, float duration, float gain)
        {
            int count = (int)(SampleRate * duration);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float k = i / (float)count;
                float frequency = Mathf.Lerp(startFrequency, endFrequency, k);
                phase += 2f * Mathf.PI * frequency / SampleRate;
                data[i] = Mathf.Sin(phase) * Mathf.Exp(-k * 6f);
            }

            return Create(name, Normalize(data, gain));
        }

        /// <summary>심장 소리 (쿵-쿵).</summary>
        public static AudioClip Heartbeat()
        {
            const float duration = 0.7f;
            int count = (int)(SampleRate * duration);
            var data = new float[count];
            AddThump(data, 0f, 58f, 0.9f);
            AddThump(data, 0.24f, 52f, 0.6f);
            return Create("Heartbeat", Normalize(data, 0.9f));
        }

        /// <summary>사신 대사용 낮게 왜곡된 짧은 소리 (음성 연기 대신, CLAUDE.md 6-5).</summary>
        public static AudioClip DealerVoice(int seed)
        {
            const float duration = 0.75f;
            int count = (int)(SampleRate * duration);
            var data = new float[count];
            var random = new System.Random(seed);
            float baseFrequency = 70f + (float)random.NextDouble() * 25f;
            float phase = 0f;
            float noise = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float frequency = baseFrequency * (1f + 0.08f * Mathf.Sin(t * 5f));
                phase += 2f * Mathf.PI * frequency / SampleRate;
                float saw = 0f;
                for (int h = 1; h <= 6; h++)
                {
                    saw += Mathf.Sin(phase * h) / h;
                }

                noise += ((float)random.NextDouble() * 2f - 1f - noise) * 0.15f;
                float tremolo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 11f * t);
                float envelope = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((duration - t) / 0.25f);
                float s = (saw * 0.8f + noise * 0.6f) * tremolo * envelope;
                data[i] = (float)System.Math.Tanh(s * 2.5f); // 소프트 클리핑으로 거칠게
            }

            return Create("DealerVoice" + seed, Normalize(data, 0.75f));
        }

        /// <summary>
        /// 의자째 어둠 속으로 끌려가는 소리: 처음에 의자가 덜컥 뒤로 밀리는 "쿵", 이어서 의자 다리가 바닥을 긁는
        /// 덜덜거리는 마찰음이 점점 멀어진다.
        /// </summary>
        public static AudioClip Drag(int seed)
        {
            const float duration = 2.6f;
            int count = (int)(SampleRate * duration);
            var data = new float[count];
            var random = new System.Random(seed);
            float low = 0f;
            float lower = 0f;
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)random.NextDouble() * 2f - 1f;
                low += (white - low) * 0.3f;
                lower += (white - lower) * 0.03f;
                float band = low - lower; // 거친 마찰 대역

                // 붙었다 미끄러졌다 하는 덜덜거림 (점점 느려진다)
                float stutterRate = Mathf.Lerp(16f, 9f, t / duration);
                float stutter = Mathf.Sin(2f * Mathf.PI * stutterRate * t + 2.5f * Mathf.Sin(2f * Mathf.PI * 1.3f * t)) > -0.2f ? 1f : 0.25f;
                phase += 2f * Mathf.PI * (540f + 90f * Mathf.Sin(2f * Mathf.PI * 1.7f * t)) / SampleRate;
                float squeal = Mathf.Sin(phase) * 0.12f * Mathf.Clamp01(Mathf.Sin(2f * Mathf.PI * 0.8f * t));
                float distance = Mathf.Exp(-t * 1.1f);
                float attack = Mathf.Clamp01((t - 0.12f) / 0.05f);
                float s = (band * 1.6f * stutter + squeal) * distance * attack;

                // 처음의 덜컥 (낮은 쿵)
                if (t < 0.3f)
                {
                    s += Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 16f) * 1.4f;
                }

                data[i] = s;
            }

            return Create("Drag", Normalize(data, 0.8f));
        }

        private static void AddThump(float[] data, float start, float frequency, float gain)
        {
            int offset = (int)(start * SampleRate);
            for (int i = offset; i < data.Length; i++)
            {
                float t = (i - offset) / (float)SampleRate;
                data[i] += Mathf.Sin(2f * Mathf.PI * frequency * t) * Mathf.Exp(-t * 18f) * Mathf.Clamp01(t / 0.005f) * gain;
            }
        }

        private static float Sin(float frequency, float t)
        {
            return Mathf.Sin(2f * Mathf.PI * frequency * t);
        }

        private static float[] Normalize(float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (float value in data)
            {
                max = Mathf.Max(max, Mathf.Abs(value));
            }

            float scale = peak / max;
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= scale;
            }

            return data;
        }

        private static AudioClip Create(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
