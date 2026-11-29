using System;
using System.Runtime.InteropServices;
using AOT;
using ManagedBass;
using MajdataPlay.IO;
using UnityEngine;

namespace MajdataPlay.Alpha
{
    internal sealed class AlphaNoiseAudio : IDisposable
    {
        static readonly DSPProcedure Callback = OnBassAudio;
        readonly AlphaNoiseLowPass filter;
        readonly int channel, dsp, channels, sampleRate, bytesPerSample;
        readonly AudioSource source;
        readonly bool bypassEffects;
        readonly AlphaNoiseUnityAudio unity;
        GCHandle context;

        internal AlphaNoiseAudio(AudioSampleWrap music)
        {
            if (music is UnityAudioSample unityMusic)
            {
                source = unityMusic.NoiseFilterSource;
                filter = new AlphaNoiseLowPass(8);
                bypassEffects = source.bypassEffects;
                source.bypassEffects = false;
                unity = source.gameObject.AddComponent<AlphaNoiseUnityAudio>();
                unity.Filter = filter;
                return;
            }
            channel = music is BassAudioSample bass ? bass.NoiseFilterChannel :
                music is BassSimpleAudioSample simple ? simple.NoiseFilterChannel :
                throw new NotSupportedException("严格噪域不支持此音频后端");
            if (!Bass.ChannelGetInfo(channel, out var info))
                throw new InvalidOperationException("读取噪域音频通道失败：" + Bass.LastError);
            channels = info.Channels;
            sampleRate = info.Frequency;
            bytesPerSample = (info.Flags & BassFlags.Float) != 0 || Bass.GetConfig(Configuration.FloatDSP) != 0 ? 4 :
                (info.Flags & BassFlags.Byte) != 0 ? 1 : 2;
            filter = new AlphaNoiseLowPass(channels);
            context = GCHandle.Alloc(this);
            dsp = Bass.ChannelSetDSP(channel, Callback, GCHandle.ToIntPtr(context));
            if (dsp == 0) { context.Free(); throw new InvalidOperationException("启用噪域低通失败：" + Bass.LastError); }
        }

        internal void SetTouching(bool touching) => filter.SetTouching(touching);

        [MonoPInvokeCallback(typeof(DSPProcedure))]
        static void OnBassAudio(int handle, int channel, IntPtr buffer, int length, IntPtr user) =>
            ((AlphaNoiseAudio)GCHandle.FromIntPtr(user).Target).ProcessBass(buffer, length);

        unsafe void ProcessBass(IntPtr buffer, int length)
        {
            if (bytesPerSample == 4) { filter.Process(new Span<float>((void*)buffer, length / 4), channels, sampleRate); return; }
            filter.BeginBuffer();
            var count = length / bytesPerSample;
            for (var frame = 0; frame < count; frame += channels)
            {
                var filtering = filter.BeginFrame(sampleRate);
                for (var c = 0; c < channels; c++)
                {
                    var index = frame + c;
                    var input = bytesPerSample == 2 ? ((short*)buffer)[index] / 32768f : (((byte*)buffer)[index] - 128) / 128f;
                    var output = filter.Sample(input, c, filtering);
                    if (!filtering) continue;
                    if (bytesPerSample == 2) ((short*)buffer)[index] = (short)Math.Clamp(Math.Round(output * 32768), short.MinValue, short.MaxValue);
                    else ((byte*)buffer)[index] = (byte)Math.Clamp(Math.Round(output * 128 + 128), 0, 255);
                }
            }
        }

        public void Dispose()
        {
            if (source) { unity.Filter = null; UnityEngine.Object.Destroy(unity); source.bypassEffects = bypassEffects; }
            if (dsp == 0) return;
            try { if (!Bass.ChannelRemoveDSP(channel, dsp)) throw new InvalidOperationException("移除噪域低通失败：" + Bass.LastError); }
            finally { context.Free(); }
        }
    }
}
