using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace FrackSpellTimers
{
    internal interface ICommandVoice : IDisposable
    {
        string Status { get; }
        Command Recognize(byte[] audio, ChampionLineup lineup, TimeSpan? gameTime);
    }

    internal sealed class WhisperVoice : ICommandVoice
    {
        private readonly string directory;
        private readonly CancellationToken stop;
        public string Status { get; private set; }

        internal WhisperVoice(string directory, CancellationToken stop)
        {
            this.directory = directory;
            this.stop = stop;
        }

        public Command Recognize(byte[] audio, ChampionLineup lineup, TimeSpan? gameTime)
        {
            byte[] speech = SpeechAudio.Prepare(audio);
            if (speech.Length == 0)
            {
                Status = "La señal del micrófono fue demasiado baja.";
                return null;
            }
            Command command;
            string transcript = Transcribe(speech, lineup, false);
            if (!VoiceSyntax.TryParse(transcript, lineup, out command) && transcript.Length != 0)
            {
                string second = Transcribe(speech, lineup, true);
                if (VoiceSyntax.TryParse(second, lineup, out command)) transcript = second;
            }
            if (VoiceSyntax.TryParse(transcript, lineup, out command))
            {
                Status = transcript;
                return command;
            }
            Status = transcript.Length == 0 ? "Whisper no encontró voz en la grabación." :
                "Revisá el dictado: «" + transcript + "».";
            return null;
        }

        private string Transcribe(byte[] pcm, ChampionLineup lineup, bool guided)
        {
            stop.ThrowIfCancellationRequested();
            if (!guided) return Run(pcm, lineup, null);
            string grammar = "dictado-" + Guid.NewGuid().ToString("N") + ".gbnf";
            string path = Path.Combine(directory, grammar);
            try
            {
                File.WriteAllText(path, WhisperGrammar.Build(lineup), new UTF8Encoding(false));
                return Run(pcm, lineup, grammar);
            }
            finally { File.Delete(path); }
        }

        private string Run(byte[] pcm, ChampionLineup lineup, string grammar)
        {
            string names = lineup == null ? "" : string.Join(", ", lineup.Champions.Select(c =>
                Regex.Replace(c.Name, @"[^\p{L}\p{N} '-]", "")));
            // One encoder frame spans 20 ms of 16 kHz mono PCM. Include the WAV padding and a margin.
            int frames = (pcm.Length + 639) / 640;
            int context = grammar == null ? Math.Max(192, frames + 80) : Math.Max(640, frames + 80);
            var start = new ProcessStartInfo
            {
                FileName = Path.Combine(directory, "whisper-cli.exe"),
                WorkingDirectory = directory,
                Arguments = "-m " + WhisperFiles.Model + " -l es -ng -t " + Math.Min(4, Math.Max(1, Environment.ProcessorCount / 2)) +
                    // Keep the stdout segment callback enabled for stdin audio. No output file is requested.
                    " -ac " + Math.Min(1500, context) + " -bs 3 -nf -np -nt -of transcripcion -f -" +
                    (grammar == null ? "" : " --grammar " + grammar + " --grammar-rule comando --grammar-penalty 8") +
                    " --prompt \"Minutos y segundos en League of Legends. Top, jungla, mid, ADC, sup, support. " + names + "\"",
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8
            };
            using (var process = Process.Start(start))
            using (stop.Register(() => StopProcess(process)))
            {
                try
                {
                    try { process.PriorityClass = ProcessPriorityClass.BelowNormal; }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                    var text = process.StandardOutput.ReadToEndAsync();
                    var errors = process.StandardError.ReadToEndAsync();
                    var input = Task.Run(() =>
                    {
                        using (var pipe = process.StandardInput.BaseStream) WriteWave(pipe, pcm);
                    });
                    if (!process.WaitForExit(60000))
                    {
                        StopProcess(process);
                        throw new TimeoutException("Whisper tardó demasiado en responder.");
                    }
                    stop.ThrowIfCancellationRequested();
                    Task.WaitAll(text, errors);
                    try { input.GetAwaiter().GetResult(); }
                    catch (IOException) { if (process.ExitCode == 0) throw; }
                    if (process.ExitCode != 0) throw new InvalidOperationException("Whisper no pudo procesar el audio (código " + process.ExitCode + ").");
                    return Regex.Replace(text.Result.Trim(), @"\s+", " ");
                }
                finally { StopProcess(process); }
            }
        }

        private static void StopProcess(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        internal static void WriteWave(Stream output, byte[] pcm)
        {
            int leadBytes = Microphone.SampleRate / 2;
            int length = Math.Max(2 * Microphone.SampleRate * 2, leadBytes + pcm.Length + Microphone.SampleRate);
            int tailBytes = length - leadBytes - pcm.Length;
            using (var writer = new BinaryWriter(output, Encoding.ASCII, true))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + length);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(Microphone.SampleRate);
                writer.Write(Microphone.SampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(length);
                writer.Write(new byte[leadBytes]);
                writer.Write(pcm);
                writer.Write(new byte[tailBytes]);
            }
        }

        public void Dispose() { }
    }
}
