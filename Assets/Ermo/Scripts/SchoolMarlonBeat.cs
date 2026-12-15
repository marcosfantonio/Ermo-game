using UnityEngine;

namespace Ermo
{
    // Detecta os graves da música do laboratório no thread de áudio e expõe
    // um pulso de batida que as luzes de festa usam no Update.
    public sealed class SchoolMarlonBeat : MonoBehaviour
    {
        volatile float pulse;
        volatile float energy;
        public float Pulse => pulse;
        public float Energy => energy;

        int sampleRate = 48000;
        float bass, slow, envelope, cooldown;

        void Awake()
        {
            sampleRate = Mathf.Max(8000, AudioSettings.outputSampleRate);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (channels <= 0 || data == null || data.Length == 0) return;
            double dt = 1.0 / sampleRate;
            float lp = (float)(1.0 - System.Math.Exp(-2.0 * System.Math.PI * 150.0 * dt));
            float envDecay = (float)System.Math.Exp(-dt / .15);
            float slowCoef = (float)(1.0 - System.Math.Exp(-dt / 1.4));
            float pulseDecay = (float)System.Math.Exp(-dt / .17);
            float energyCoef = (float)(1.0 - System.Math.Exp(-dt / .08));
            float p = pulse;
            float e = energy;
            int frames = data.Length / channels;
            float step = (float)dt;
            for (int f = 0; f < frames; f++)
            {
                int i = f * channels;
                float s = 0f;
                for (int c = 0; c < channels; c++) s += data[i + c];
                s /= channels;
                bass += (s - bass) * lp;
                float a = bass >= 0f ? bass : -bass;
                envelope *= envDecay;
                if (a > envelope) envelope = a;
                slow += (a - slow) * slowCoef;
                cooldown -= step;
                if (cooldown <= 0f && envelope > .035f && envelope > slow * 1.45f + .015f)
                {
                    p = 1f;
                    cooldown = .11f;
                }
                p *= pulseDecay;
                e += (a - e) * energyCoef;
            }
            pulse = p;
            energy = Mathf.Clamp01(e * 3.5f);
        }
    }
}
