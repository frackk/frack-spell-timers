using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Speech.Recognition.SrgsGrammar;

namespace FrackSpellTimers
{
    internal sealed class Voice : IDisposable
    {
        private readonly SpeechRecognitionEngine engine;
        private readonly CultureInfo culture;
        private readonly Grammar roleGrammar;
        private readonly List<Grammar> championGrammars = new List<Grammar>();
        private string grammarLineup;
        private DictationGrammar dictation;
        private bool triedDictation;

        internal string Status { get; private set; }

        internal Voice()
        {
            RecognizerInfo recognizer = SpeechRecognitionEngine.InstalledRecognizers()
                .OrderByDescending(item => item.Culture.Name == "es-AR")
                .FirstOrDefault(item => item.Culture.TwoLetterISOLanguageName == "es");
            if (recognizer == null)
                throw new InvalidOperationException("Windows no detecta un reconocedor de voz en español.");

            engine = new SpeechRecognitionEngine(recognizer);
            culture = recognizer.Culture;
            try
            {
                engine.InitialSilenceTimeout = TimeSpan.FromSeconds(2);
                engine.BabbleTimeout = TimeSpan.FromSeconds(2);
                engine.EndSilenceTimeout = TimeSpan.FromMilliseconds(650);
                engine.EndSilenceTimeoutAmbiguous = TimeSpan.FromMilliseconds(850);
                engine.MaxAlternates = 10;
                roleGrammar = CreateGrammar(culture);
                engine.LoadGrammar(roleGrammar);
            }
            catch
            {
                engine.Dispose();
                throw;
            }
        }

        internal Command Recognize(byte[] audio, ChampionLineup lineup, TimeSpan? gameTime = null)
        {
            audio = SpeechAudio.Prepare(audio);
            if (audio.Length == 0)
            {
                Status = "La señal del micrófono fue demasiado baja.";
                return null;
            }

            Status = "No entendí el tiempo y el rol o campeón.";
            UseLineup(lineup);
            var choices = new VoiceChoices(gameTime);
            RecognizeAudio(audio, lineup, choices, false);
            Command command = choices.Resolve();
            if (command != null || !TryLoadDictation()) return command;

            roleGrammar.Enabled = false;
            try
            {
                foreach (var grammar in championGrammars) grammar.Enabled = false;
                dictation.Enabled = true;
                RecognizeAudio(audio, lineup, choices, true);
                return choices.Resolve();
            }
            finally
            {
                dictation.Enabled = false;
                roleGrammar.Enabled = true;
                foreach (var grammar in championGrammars) grammar.Enabled = true;
            }
        }

        private void UseLineup(ChampionLineup lineup)
        {
            string signature = lineup == null ? "" : lineup.Signature;
            if (signature == grammarLineup) return;
            foreach (var grammar in championGrammars) engine.UnloadGrammar(grammar);
            championGrammars.Clear();
            grammarLineup = signature;
            if (signature.Length == 0) return;
            string[] allNames = lineup.Aliases.ToArray();
            if (allNames.Length == 0 || LoadChampionNames(allNames)) return;
            foreach (var champion in lineup.Champions)
            {
                string[] names = lineup.Aliases.Where(alias => lineup.FindRole(alias) == champion.Role).ToArray();
                if (names.Length == 0) continue;
                if (!LoadChampionNames(names) && names.Length > 1)
                    foreach (string alias in names) LoadChampionNames(new[] { alias });
            }
        }

        private bool LoadChampionNames(string[] names)
        {
            try
            {
                var grammar = BuildGrammar(culture, names);
                engine.LoadGrammar(grammar);
                championGrammars.Add(grammar);
                return true;
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (FormatException) { }
            catch (COMException) { }
            return false;
        }

        private void RecognizeAudio(byte[] audio, ChampionLineup lineup, VoiceChoices choices, bool freeDictation)
        {
            using (var stream = new MemoryStream(audio, false))
            {
                var format = new SpeechAudioFormatInfo(Microphone.SampleRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono);
                engine.SetInputToAudioStream(stream, format);
                try
                {
                    RecognitionResult result = engine.Recognize();
                    if (result == null) return;
                    if (!freeDictation || choices.Count == 0) Status = "No pude confirmar: «" + result.Text + "».";
                    foreach (var phrase in new[] { (RecognizedPhrase)result }.Concat(result.Alternates))
                    {
                        Command command;
                        if (phrase.Confidence >= 0.36f && TryReadPhrase(phrase, lineup, out command))
                            choices.Add(command, phrase.Confidence, freeDictation);
                    }
                }
                finally { engine.SetInputToNull(); }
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

        internal Command Emulate(string text, ChampionLineup lineup = null)
        {
            UseLineup(lineup);
            var result = engine.EmulateRecognize(text);
            Command command;
            return result != null && TryReadPhrase(result, lineup, out command) ? command : null;
        }

        private static bool TryReadPhrase(RecognizedPhrase phrase, ChampionLineup lineup, out Command command)
        {
            string spoken = string.Join(" ", phrase.Words.Select(word => word.LexicalForm));
            return VoiceSyntax.TryParse(spoken, lineup, out command) || VoiceSyntax.TryParse(phrase.Text, lineup, out command);
        }

        internal static Grammar CreateGrammar(CultureInfo culture, ChampionLineup lineup = null)
        {
            var names = Command.Roles.Values.SelectMany(role => role);
            if (lineup != null) names = names.Concat(lineup.Aliases);
            return BuildGrammar(culture, names.Distinct().ToArray());
        }

        private static Grammar BuildGrammar(CultureInfo culture, string[] names)
        {
            var seconds = new SrgsItem(
                new SrgsItem(0, 1, new SrgsOneOf(VoiceSyntax.Separators)),
                new SrgsOneOf(VoiceSyntax.NumberForms(60)),
                new SrgsItem(0, 1, new SrgsOneOf("segundo", "segundos")));
            var time = new SrgsRule("tiempo",
                new SrgsItem(0, 1, new SrgsOneOf(VoiceSyntax.Prefixes)),
                new SrgsOneOf(VoiceSyntax.NumberForms(100)),
                new SrgsItem(0, 1, new SrgsOneOf(seconds, new SrgsItem("minuto"), new SrgsItem("minutos"))));
            var target = new SrgsRule("destino", new SrgsOneOf(names));
            var spell = new SrgsRule("hechizo", new SrgsOneOf(Command.Spells.Values.SelectMany(list => list).Distinct().ToArray()));
            var order = new SrgsOneOf(
                new SrgsItem(new SrgsRuleRef(time), new SrgsRuleRef(target), new SrgsItem(0, 1, new SrgsRuleRef(spell))),
                new SrgsItem(new SrgsRuleRef(target), new SrgsRuleRef(time), new SrgsItem(0, 1, new SrgsRuleRef(spell))),
                new SrgsItem(new SrgsRuleRef(target), new SrgsRuleRef(spell), new SrgsRuleRef(time)));
            var root = new SrgsRule("comando", order) { Scope = SrgsRuleScope.Public };
            var document = new SrgsDocument(root) { Culture = culture };
            document.Rules.Add(time, target, spell);
            return new Grammar(document);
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
        internal bool Active { get; private set; }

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
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void Start()
        {
            Check(waveInAddBuffer(device, header, HeaderSize));
            Check(waveInStart(device));
            Active = true;
        }

        internal byte[] Finish()
        {
            Check(waveInReset(device));
            Active = false;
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
