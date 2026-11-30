using System;
using System.IO;
using System.Media;
using System.Text;

namespace FrackSpellTimers
{
    internal static class Feedback
    {
        private static readonly Lazy<SoundPlayer> StartTone = Sample("listen", 0.16, 630, 42);
        private static readonly Lazy<SoundPlayer> CopiedTone = Sample("copied", 0.28, 930, 64);
        private static readonly Lazy<SoundPlayer> ClickTone = Sample("click", 0.20, 520, 36);
        private static readonly Lazy<SoundPlayer> ChangeTone = Sample("change", 0.18, 670, 38);
        private static readonly Lazy<SoundPlayer> ClearTone = Sample("clear", 0.22, 390, 48);
        private static readonly Lazy<SoundPlayer> KeyTone = Sample("key", 0.12, 410, 28);

        internal static void Listening() { Play(StartTone.Value); }
        internal static void Copied() { Play(CopiedTone.Value); }
        internal static void Click() { Play(ClickTone.Value); }
        internal static void Change() { Play(ChangeTone.Value); }
        internal static void Clear() { Play(ClearTone.Value); }
        internal static void Key() { Play(KeyTone.Value); }

        private static void Play(SoundPlayer tone)
        {
            try { tone.Play(); }
            catch (InvalidOperationException) { }
            catch (TimeoutException) { }
        }

        private static Lazy<SoundPlayer> Sample(string name, double gain, int frequency, int duration)
        {
            return new Lazy<SoundPlayer>(() =>
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Media", "Sounds", name + ".wav");
                try
                {
                    byte[] wave = File.ReadAllBytes(path);
                    if (ApplyGain(wave, gain)) return new SoundPlayer(new MemoryStream(wave, false));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return Tone(frequency, duration, 740);
            });
        }

        internal static bool ApplyGain(byte[] wave, double gain)
        {
            if (wave.Length < 44 || Encoding.ASCII.GetString(wave, 0, 4) != "RIFF" ||
                Encoding.ASCII.GetString(wave, 8, 4) != "WAVE") return false;

            bool pcm16 = false;
            for (int chunk = 12; chunk <= wave.Length - 8;)
            {
                string name = Encoding.ASCII.GetString(wave, chunk, 4);
                int length = BitConverter.ToInt32(wave, chunk + 4);
                int start = chunk + 8;
                if (length < 0 || length > wave.Length - start) return false;
                if (name == "fmt " && length >= 16)
                    pcm16 = BitConverter.ToInt16(wave, start) == 1 && BitConverter.ToInt16(wave, start + 14) == 16;
                if (name == "data")
                {
                    if (!pcm16 || length == 0 || length % 2 != 0) return false;
                    for (int i = start; i < start + length; i += 2)
                    {
                        short sample = (short)(BitConverter.ToInt16(wave, i) * gain);
                        wave[i] = (byte)sample;
                        wave[i + 1] = (byte)(sample >> 8);
                    }
                    return true;
                }
                chunk = start + length + (length & 1);
            }
            return false;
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
