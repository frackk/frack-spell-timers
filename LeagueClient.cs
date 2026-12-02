using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace FrackSpellTimers
{
    internal enum LeaguePhase { Unknown, Lobby, Draft, Loading, InGame, Ended }

    internal sealed class MatchObservation
    {
        internal readonly TimeSpan? Time;
        internal readonly LeaguePhase Phase;
        internal readonly bool TlsFailed;
        internal readonly bool LineupChecked;
        internal readonly ChampionLineup Lineup;

        internal MatchObservation(TimeSpan? time, LeaguePhase phase, bool tlsFailed, bool lineupChecked = false, ChampionLineup lineup = null)
        {
            Time = time;
            Phase = phase;
            TlsFailed = tlsFailed;
            LineupChecked = lineupChecked;
            Lineup = lineup;
        }
    }

    internal static class LeagueClient
    {
        internal static LeaguePhase ReadPhase()
        {
            string value = ReadClient("/lol-gameflow/v1/gameflow-phase",
                stream => (string)new DataContractJsonSerializer(typeof(string)).ReadObject(stream));
            if (value != null) return PhaseOf(value);
            foreach (Process game in Process.GetProcessesByName("League of Legends"))
            {
                game.Dispose();
                return LeaguePhase.Loading;
            }
            return LeaguePhase.Unknown;
        }

        internal static T ReadClient<T>(string path, Func<Stream, T> read) where T : class
        {
            foreach (string root in InstallRoots())
            {
                int port;
                string password;
                if (!TryReadConnection(root, out port, out password)) continue;
                var request = LiveMatchClock.LocalRequest("https://127.0.0.1:" + port + path);
                request.Headers[HttpRequestHeader.Authorization] = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("riot:" + password));
                try
                {
                    using (var response = request.GetResponse())
                    using (var stream = response.GetResponseStream())
                        return read(stream);
                }
                catch (WebException error) { if (error.Response != null) error.Response.Dispose(); }
                catch (IOException) { }
                catch (SerializationException) { }
            }
            return null;
        }

        internal static LeaguePhase PhaseOf(string value)
        {
            switch (value)
            {
                case "ChampSelect": return LeaguePhase.Draft;
                case "GameStart":
                case "Reconnect": return LeaguePhase.Loading;
                case "InProgress": return LeaguePhase.InGame;
                case "WaitingForStats":
                case "PreEndOfGame":
                case "EndOfGame": return LeaguePhase.Ended;
                case "None":
                case "Lobby":
                case "Matchmaking":
                case "ReadyCheck": return LeaguePhase.Lobby;
                default: return LeaguePhase.Unknown;
            }
        }

        private static bool TryReadConnection(string root, out int port, out string password)
        {
            port = 0;
            password = null;
            string file = Path.Combine(root, "lockfile");
            if (!File.Exists(file)) return false;
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                    return ParseConnection(reader.ReadToEnd(), out port, out password);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static bool ParseConnection(string text, out int port, out string password)
        {
            port = 0;
            password = null;
            string[] values = text.Trim().Split(':');
            int pid;
            if (values.Length != 5 || !string.Equals(values[0], "LeagueClient", StringComparison.OrdinalIgnoreCase) ||
                !int.TryParse(values[1], out pid) || pid <= 0 || !int.TryParse(values[2], out port) ||
                port < 1 || port > 65535 || values[3].Length == 0 || values[4] != "https") return false;
            password = values[3];
            return true;
        }

        private static IEnumerable<string> InstallRoots()
        {
            var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                @"C:\Riot Games\League of Legends",
                @"C:\Program Files (x86)\Riot Games\League of Legends"
            };
            string metadata = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games", "RiotClientInstalls.json");
            try
            {
                if (File.Exists(metadata))
                    using (var file = File.OpenRead(metadata))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(InstallMetadata),
                            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
                        var config = (InstallMetadata)serializer.ReadObject(file);
                        if (config != null && config.Clients != null)
                            foreach (string root in config.Clients.Keys)
                                if (root.Length >= 3 && root[1] == ':' && (root[2] == '\\' || root[2] == '/') && root.IndexOfAny(Path.GetInvalidPathChars()) < 0)
                                    roots.Add(root.Replace('/', '\\').TrimEnd('\\'));
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SerializationException) { }
            return roots;
        }

        [DataContract]
        private sealed class InstallMetadata
        {
            [DataMember(Name = "associated_client")]
            public Dictionary<string, string> Clients { get; set; }
        }
    }
}
