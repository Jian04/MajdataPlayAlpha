using UnityEngine;

namespace MajdataPlay.Alpha
{
    internal sealed class AlphaNoiseUnityAudio : MonoBehaviour
    {
        internal AlphaNoiseLowPass Filter;
        int sampleRate;
        void Awake() => sampleRate = AudioSettings.outputSampleRate;
        void OnAudioFilterRead(float[] data, int channels) => Filter?.Process(data, channels, sampleRate);
    }
}
