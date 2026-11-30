using System;
using System.IO;
using System.Media;
using System.Text;

namespace FrackSpellTimers
{
    internal static class Feedback
    {
        private static readonly SoundPlayer StartTone = Tone(630, 42, 750);
        private static readonly SoundPlayer CopiedTone = Tone(930, 64, 1140);

        internal static void Listening() { Play(StartTone); }
        internal static void Copied() { Play(CopiedTone); }

        private static void Play(SoundPlayer tone)
        {
            try { tone.Play(); }
            catch (InvalidOperationException) { }
            catch (TimeoutException) { }
        }

        private static SoundPlayer Tone(int frequency, int milliseconds, int volume)
        {
            const int rate = 16000;
            int samples = rate * milliseconds / 1000;
            var memory = new MemoryStream(44 + samples * 2);
            using (var wave = new BinaryWriter(memory, Encoding.ASCII, true))
            {
                wave.Write(Encoding.ASCII.GetBytes("RIFF"));
                wave.Write(36 + samples * 2);
                wave.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                wave.Write(16);
                wave.Write((short)1);
                wave.Write((short)1);
                wave.Write(rate);
                wave.Write(rate * 2);
                wave.Write((short)2);
                wave.Write((short)16);
                wave.Write(Encoding.ASCII.GetBytes("data"));
                wave.Write(samples * 2);
                for (int i = 0; i < samples; i++)
                {
                    double envelope = Math.Sin(Math.PI * i / (samples - 1));
                    double signal = Math.Sin(2 * Math.PI * frequency * i / rate);
                    wave.Write((short)(volume * envelope * signal));
                }
            }
            memory.Position = 0;
            return new SoundPlayer(memory);
        }
    }
}
