using System;
using System.Collections.Generic;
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
        private const float MinimumConfidence = 0.57f;
        private readonly SpeechRecognitionEngine engine;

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
                engine.EndSilenceTimeout = TimeSpan.FromMilliseconds(130);
                engine.EndSilenceTimeoutAmbiguous = TimeSpan.FromMilliseconds(320);
                engine.LoadGrammar(CreateGrammar(recognizer.Culture));
            }
            catch
            {
                engine.Dispose();
                throw;
            }
        }

        internal Command Recognize(byte[] audio)
        {
            using (var stream = new MemoryStream(audio, false))
            {
                var format = new SpeechAudioFormatInfo(Microphone.SampleRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono);
                engine.SetInputToAudioStream(stream, format);
                try
                {
                    RecognitionResult result = engine.Recognize();
                    if (result == null || result.Confidence < MinimumConfidence) return null;
                    return ReadCommand(result);
                }
                finally
                {
                    engine.SetInputToNull();
                }
            }
        }

        internal Command Emulate(string text)
        {
            var result = engine.EmulateRecognize(text);
            return result == null ? null : ReadCommand(result);
        }

        private static Command ReadCommand(RecognitionResult result)
        {
            SemanticValue data = result.Semantics;
            int second = data.ContainsKey("second") ? (int)data["second"].Value : 0;
            return new Command((int)data["minute"].Value, second,
                (string)data["role"].Value, data.ContainsKey("spell") ? (string)data["spell"].Value : "flash");
        }

        internal static Grammar CreateGrammar(CultureInfo culture)
        {
            var phrase = new GrammarBuilder { Culture = culture };
            phrase.Append(new SemanticResultKey("minute", NumberChoices(100, culture)));
            var seconds = new GrammarBuilder { Culture = culture };
            seconds.Append(new GrammarBuilder(new Choices("con", "minutos", "minuto", "dos puntos")) { Culture = culture }, 0, 1);
            seconds.Append(new SemanticResultKey("second", NumberChoices(60, culture)));
            seconds.Append(new GrammarBuilder("segundos") { Culture = culture }, 0, 1);
            phrase.Append(seconds, 0, 1);
            phrase.Append(new SemanticResultKey("role", LabelChoices(Command.Roles, culture)));
            var spell = new GrammarBuilder { Culture = culture };
            spell.Append(new SemanticResultKey("spell", LabelChoices(Command.Spells, culture)));
            phrase.Append(spell, 0, 1);
            return new Grammar(phrase);
        }

        private static GrammarBuilder NumberChoices(int limit, CultureInfo culture)
        {
            var choices = new Choices();
            for (int number = 0; number < limit; number++)
            {
                AddMeaning(choices, culture, NumberInSpanish(number), number);
                if (number < 10) AddMeaning(choices, culture, "cero " + NumberInSpanish(number), number);
            }
            return new GrammarBuilder(choices) { Culture = culture };
        }

        private static GrammarBuilder LabelChoices(Dictionary<string, string[]> labels, CultureInfo culture)
        {
            var choices = new Choices();
            foreach (var entry in labels)
                foreach (string word in entry.Value)
                    AddMeaning(choices, culture, word, entry.Key);
            return new GrammarBuilder(choices) { Culture = culture };
        }

        private static void AddMeaning(Choices choices, CultureInfo culture, string text, object meaning)
        {
            var word = new GrammarBuilder(text) { Culture = culture };
            var alternative = new GrammarBuilder { Culture = culture };
            alternative.Append(new SemanticResultValue(word, meaning));
            choices.Add(alternative);
        }

        private static readonly string[] SmallNumbers =
        {
            "cero", "uno", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez",
            "once", "doce", "trece", "catorce", "quince", "dieciséis", "diecisiete", "dieciocho", "diecinueve",
            "veinte", "veintiuno", "veintidós", "veintitrés", "veinticuatro", "veinticinco", "veintiséis",
            "veintisiete", "veintiocho", "veintinueve"
        };

        private static readonly string[] Tens = { "treinta", "cuarenta", "cincuenta", "sesenta", "setenta", "ochenta", "noventa" };

        private static string NumberInSpanish(int value)
        {
            if (value < SmallNumbers.Length) return SmallNumbers[value];
            string tens = Tens[value / 10 - 3];
            return value % 10 == 0 ? tens : tens + " y " + SmallNumbers[value % 10];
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
