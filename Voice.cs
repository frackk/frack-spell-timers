using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.AudioFormat;
using System.Speech.Recognition;

namespace FrackSpellTimers
{
    internal sealed class Voice : IDisposable
    {
        private readonly SpeechRecognitionEngine engine;
        private readonly Grammar timingGrammar;
        private DictationGrammar dictation;
        private bool triedDictation;

        internal string LastHeard { get; private set; }

        internal Voice()
        {
            RecognizerInfo recognizer = SpeechRecognitionEngine.InstalledRecognizers()
                .OrderByDescending(item => item.Culture.Name == "es-AR")
                .FirstOrDefault(item => item.Culture.TwoLetterISOLanguageName == "es");
            if (recognizer == null)
                throw new InvalidOperationException("Windows no detecta un reconocedor de voz en español.");

            engine = new SpeechRecognitionEngine(recognizer);
            try
            {
                engine.InitialSilenceTimeout = TimeSpan.FromSeconds(2);
                engine.BabbleTimeout = TimeSpan.FromSeconds(2);
                engine.EndSilenceTimeout = TimeSpan.FromMilliseconds(220);
                engine.EndSilenceTimeoutAmbiguous = TimeSpan.FromMilliseconds(420);
                engine.MaxAlternates = 4;
                timingGrammar = CreateGrammar(recognizer.Culture);
                engine.LoadGrammar(timingGrammar);
            }
            catch
            {
                engine.Dispose();
                throw;
            }
        }

        internal Command Recognize(byte[] audio)
        {
            LastHeard = null;
            Command command = RecognizeAudio(audio, 0.43f);
            if (command != null || !TryLoadDictation()) return command;

            timingGrammar.Enabled = false;
            dictation.Enabled = true;
            try { return RecognizeAudio(audio, 0.48f); }
            finally
            {
                dictation.Enabled = false;
                timingGrammar.Enabled = true;
            }
        }

        private Command RecognizeAudio(byte[] audio, float confidence)
        {
            using (var stream = new MemoryStream(audio, false))
            {
                var format = new SpeechAudioFormatInfo(Microphone.SampleRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono);
                engine.SetInputToAudioStream(stream, format);
                try
                {
                    RecognitionResult result = engine.Recognize();
                    if (result == null) return null;
                    LastHeard = result.Text;
                    Command command;
                    if (result.Confidence >= confidence && TryReadPhrase(result, out command)) return command;
                    foreach (RecognizedPhrase alternative in result.Alternates)
                        if (alternative.Confidence >= confidence && TryReadPhrase(alternative, out command)) return command;
                    return null;
                }
                finally
                {
                    engine.SetInputToNull();
                }
            }
        }

        private bool TryLoadDictation()
        {
            if (triedDictation) return dictation != null;
            triedDictation = true;
            try
            {
                var fallback = new DictationGrammar { Enabled = false };
                engine.LoadGrammar(fallback);
                dictation = fallback;
            }
            catch (InvalidOperationException) { }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            catch (COMException) { }
            return dictation != null;
        }

        internal Command Emulate(string text)
        {
            var result = engine.EmulateRecognize(text);
            Command command;
            return result != null && TryReadPhrase(result, out command) ? command : null;
        }

        private static bool TryReadPhrase(RecognizedPhrase phrase, out Command command)
        {
            if (VoiceSyntax.TryParse(phrase.Text, out command)) return true;
            return VoiceSyntax.TryParse(string.Join(" ", phrase.Words.Select(word => word.LexicalForm)), out command);
        }

        internal static Grammar CreateGrammar(CultureInfo culture)
        {
            var phrase = new GrammarBuilder { Culture = culture };
            phrase.Append(new GrammarBuilder("minuto") { Culture = culture }, 0, 1);
            phrase.Append(new Choices(VoiceSyntax.NumberForms(100)));
            var seconds = new GrammarBuilder { Culture = culture };
            seconds.Append(new GrammarBuilder(new Choices(VoiceSyntax.Separators)) { Culture = culture }, 0, 1);
            seconds.Append(new Choices(VoiceSyntax.NumberForms(60)));
            seconds.Append(new GrammarBuilder("segundos") { Culture = culture }, 0, 1);
            phrase.Append(seconds, 0, 1);
            phrase.Append(new Choices(Command.Roles.Values.SelectMany(names => names).ToArray()));
            var spell = new GrammarBuilder(new Choices(Command.Spells.Values.SelectMany(names => names).ToArray())) { Culture = culture };
            phrase.Append(spell, 0, 1);
            return new Grammar(phrase);
        }

        public void Dispose() { engine.Dispose(); }
    }

    internal sealed class Microphone : IDisposable
    {
        internal const int SampleRate = 16000;
        internal const int Capacity = SampleRate * 2 * 8;
        private static readonly int HeaderSize = Marshal.SizeOf(typeof(WaveHeader));
        private IntPtr device;
        private IntPtr header;
        private IntPtr buffer;
        private bool prepared;

        internal Microphone()
        {
            var format = new WaveFormat { Tag = 1, Channels = 1, SampleRate = SampleRate,
                BytesPerSecond = SampleRate * 2, BlockAlignment = 2, BitsPerSample = 16 };
            Check(waveInOpen(out device, uint.MaxValue, ref format, IntPtr.Zero, IntPtr.Zero, 0));
            try
            {
                buffer = Marshal.AllocHGlobal(Capacity);
                header = Marshal.AllocHGlobal(HeaderSize);
                Marshal.StructureToPtr(new WaveHeader { Data = buffer, Length = Capacity }, header, false);
                Check(waveInPrepareHeader(device, header, HeaderSize));
                prepared = true;
                Check(waveInAddBuffer(device, header, HeaderSize));
                Check(waveInStart(device));
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal byte[] Finish()
        {
            Check(waveInReset(device));
            var completed = (WaveHeader)Marshal.PtrToStructure(header, typeof(WaveHeader));
            byte[] audio = new byte[completed.Recorded];
            Marshal.Copy(buffer, audio, 0, audio.Length);
            return audio;
        }

        public void Dispose()
        {
            if (device == IntPtr.Zero) return;
            if (prepared)
            {
                waveInReset(device);
                waveInUnprepareHeader(device, header, HeaderSize);
            }
            waveInClose(device);
            device = IntPtr.Zero;
            if (header != IntPtr.Zero) Marshal.FreeHGlobal(header);
            if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
        }

        private static void Check(uint result)
        {
            if (result == 0) return;
            var message = new System.Text.StringBuilder(256);
            waveInGetErrorText(result, message, message.Capacity);
            throw new InvalidOperationException("Micrófono: " + message);
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormat
        {
            internal ushort Tag, Channels;
            internal uint SampleRate, BytesPerSecond;
            internal ushort BlockAlignment, BitsPerSample, ExtraSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader
        {
            internal IntPtr Data;
            internal int Length, Recorded;
            internal UIntPtr User;
            internal uint Flags, Loops;
            internal IntPtr Next;
            internal UIntPtr Reserved;
        }

        [DllImport("winmm.dll")] private static extern uint waveInOpen(out IntPtr device, uint id, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] private static extern uint waveInPrepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern uint waveInAddBuffer(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern uint waveInStart(IntPtr device);
        [DllImport("winmm.dll")] private static extern uint waveInReset(IntPtr device);
        [DllImport("winmm.dll")] private static extern uint waveInUnprepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern uint waveInClose(IntPtr device);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] private static extern uint waveInGetErrorText(uint result, System.Text.StringBuilder text, int capacity);
    }
}
