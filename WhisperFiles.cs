using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;

namespace FrackSpellTimers
{
    internal static class WhisperFiles
    {
        internal const string Model = "large-v3-turbo-q5_0.bin";
        private const long ModelSize = 574041195;
        private const string RuntimeUrl = "https://github.com/ggml-org/whisper.cpp/releases/download/v1.9.2/whisper-bin-x64.zip";
        private const string RuntimeHash = "49dcc16de826f20bd53d44f947a1ae49dfa81f86cad67a64d80820cb192d674a";
        private const string ModelUrl = "https://huggingface.co/ggerganov/whisper.cpp/resolve/0b364b566045a405be7225ee1e415a073e04da77/ggml-large-v3-turbo-q5_0.bin";
        private const string ModelHash = "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2";

        internal static string Prepare(Action<string> progress, CancellationToken stop)
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlashVoz", "Voz");
            string target = Path.Combine(root, "whisper-1.9.2-large-v3-turbo-q5_0");
            if (Ready(target)) return target;
            Directory.CreateDirectory(root);
            using (var gate = new Mutex(false, @"Local\FrackSpellTimers.Voz.1.9.2"))
            {
                try { while (!gate.WaitOne(250)) stop.ThrowIfCancellationRequested(); }
                catch (AbandonedMutexException) { }
                try
                {
                    stop.ThrowIfCancellationRequested();
                    if (Ready(target)) return target;
                    string stage = Path.Combine(root, "descarga-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(stage);
                    try
                    {
                        string zip = Path.Combine(stage, "motor.zip");
                        Download(RuntimeUrl, zip, RuntimeHash, "motor de voz", progress, stop);
                        using (var archive = ZipFile.OpenRead(zip))
                        {
                            var cli = archive.Entries.Single(entry => entry.Name.Equals("whisper-cli.exe", StringComparison.OrdinalIgnoreCase));
                            string folder = cli.FullName.Substring(0, cli.FullName.Length - cli.Name.Length);
                            foreach (var entry in archive.Entries.Where(item => item == cli || item.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
                            {
                                if (entry.FullName != folder + entry.Name || entry.Name != Path.GetFileName(entry.Name)) continue;
                                entry.ExtractToFile(Path.Combine(stage, entry.Name));
                            }
                        }
                        File.Delete(zip);
                        Download(ModelUrl, Path.Combine(stage, Model), ModelHash, "modelo español multilingüe", progress, stop);
                        if (!Ready(stage)) throw new InvalidDataException("La descarga del motor quedó incompleta.");
                        if (Directory.Exists(target)) Directory.Move(target, Path.Combine(root, "incompleto-" + Guid.NewGuid().ToString("N")));
                        Directory.Move(stage, target);
                    }
                    finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
                }
                finally { gate.ReleaseMutex(); }
            }
            return target;
        }

        private static bool Ready(string dir)
        {
            var weights = new FileInfo(Path.Combine(dir, Model));
            return weights.Exists && weights.Length == ModelSize && File.Exists(Path.Combine(dir, "whisper-cli.exe"));
        }

        private static void Download(string url, string file, string expectedHash, string label, Action<string> progress, CancellationToken stop)
        {
            progress("Descargando " + label + "…");
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "FrackSpellTimers/0.12";
            request.Timeout = 30000;
            request.ReadWriteTimeout = 45000;
            using (stop.Register(request.Abort))
            using (var response = request.GetResponse())
            using (var input = response.GetResponseStream())
            using (var output = File.Create(file))
            using (var hash = SHA256.Create())
            {
                var buffer = new byte[81920];
                long total = 0;
                long lastMb = 0;
                int count;
                while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    stop.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, count);
                    hash.TransformBlock(buffer, 0, count, buffer, 0);
                    total += count;
                    long mb = total / 1000000;
                    if (mb >= lastMb + 4)
                    {
                        progress("Descargando " + label + " · " + mb + " MB");
                        lastMb = mb;
                    }
                }
                hash.TransformFinalBlock(new byte[0], 0, 0);
                if (!string.Equals(BitConverter.ToString(hash.Hash).Replace("-", ""), expectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("La descarga del " + label + " no pasó la verificación.");
            }
        }
    }
}
