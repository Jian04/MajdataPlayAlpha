using System;
using System.Threading;

namespace MajdataPlay.Alpha
{
    // Phira-Pro prpr/src/core/block_audio.rs and practice/low_pass.rs (GPL-3.0).
    // Preserve its TPT response, first-entry preset and interrupted 0.1s sweeps.
    internal sealed class AlphaNoiseLowPass
    {
        readonly double[] ic1, ic2;
        int command, countdown, rate;
        bool requested, used, enabled, releasing;
        double cutoff = 22000, target = 22000, from = 22000, duration, elapsed;
        double a1, a2, a3;

        internal AlphaNoiseLowPass(int channels) { ic1 = new double[channels]; ic2 = new double[channels]; }

        internal void SetTouching(bool touching)
        {
            if (requested == touching) return;
            requested = touching;
            Volatile.Write(ref command, touching ? 1 : 2);
        }

        internal bool BeginFrame(int sampleRate)
        {
            if (!enabled) return false;
            var sweeping = elapsed < duration;
            if (sweeping)
            {
                elapsed = Math.Min(duration, elapsed + 1d / sampleRate);
                cutoff = from + (target - from) * (elapsed / duration);
                if (elapsed == duration)
                {
                    cutoff = target;
                    countdown = 0;
                    if (releasing) { enabled = false; return false; }
                }
            }
            if (countdown == 0 || rate != sampleRate)
            {
                rate = sampleRate;
                var g = Math.Tan(Math.PI * Math.Min(cutoff, sampleRate * .49) / sampleRate);
                a1 = 1 / (1 + g * (g + 1 / (double).70710677f));
                a2 = g * a1;
                a3 = g * g * a1;
                countdown = sweeping ? 32 : int.MaxValue;
            }
            countdown--;
            return true;
        }

        internal void BeginBuffer()
        {
            var next = Interlocked.Exchange(ref command, 0);
            if (next == 0) return;
            from = cutoff;
            target = next == 1 ? 1500 : 22000;
            duration = used ? .1 : 0;
            elapsed = 0;
            releasing = next == 2;
            enabled |= next == 1;
            used |= next == 1;
            countdown = 0;
            if (duration == 0) { cutoff = target; if (releasing) enabled = false; }
        }

        internal float Sample(float input, int channel, bool filtering)
        {
            if (!filtering) { ic1[channel] = 0; ic2[channel] = input; return input; }
            var v3 = input - ic2[channel];
            var v1 = a1 * ic1[channel] + a2 * v3;
            var v2 = ic2[channel] + a2 * ic1[channel] + a3 * v3;
            ic1[channel] = 2 * v1 - ic1[channel];
            ic2[channel] = 2 * v2 - ic2[channel];
            return (float)v2;
        }

        internal void Process(Span<float> data, int channels, int sampleRate)
        {
            BeginBuffer();
            for (var frame = 0; frame < data.Length; frame += channels)
            {
                var filtering = BeginFrame(sampleRate);
                for (var channel = 0; channel < channels; channel++)
                    data[frame + channel] = Sample(data[frame + channel], channel, filtering);
            }
        }
    }
}
