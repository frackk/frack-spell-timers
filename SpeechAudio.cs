using System;

namespace FrackSpellTimers
{
    internal static class SpeechAudio
    {
        private const int Frame = Microphone.SampleRate / 100;
        internal const int Lead = Microphone.SampleRate / 16;
        private const int Tail = Microphone.SampleRate / 5;

        internal static byte[] Prepare(byte[] pcm)
        {
            int length = pcm.Length / 2;
            if (length < Frame * 3) return new byte[0];
            var filtered = new short[length];
            var levels = new double[(length + Frame - 1) / Frame];
            double previous = 0, highPass = 0, power = 0;
            int peak = 1;
            for (int i = 0; i < length; i++)
            {
                short sample = (short)(pcm[i * 2] | pcm[i * 2 + 1] << 8);
                highPass = sample - previous + 0.98 * highPass;
                previous = sample;
                int value = (int)Math.Max(-32767, Math.Min(32767, highPass));
                filtered[i] = (short)value;
                peak = Math.Max(peak, Math.Abs(value));
                power += value * value;
                if ((i + 1) % Frame == 0 || i == length - 1)
                {
                    levels[i / Frame] = Math.Sqrt(power / (i % Frame + 1));
                    power = 0;
                }
            }

            Array.Sort(levels);
            double voiceLevel = levels[levels.Length - 3];
            if (voiceLevel < 18) return new byte[0];
            double gain = Math.Max(1, Math.Min(4, Math.Min(3500 / voiceLevel, 32767.0 / peak)));
            var output = new byte[(Lead + length + Tail) * 2];
            for (int i = 0; i < length; i++)
            {
                short value = (short)(filtered[i] * gain);
                int offset = (Lead + i) * 2;
                output[offset] = (byte)value;
                output[offset + 1] = (byte)(value >> 8);
            }
            return output;
        }
    }
}
