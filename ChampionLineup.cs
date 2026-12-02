using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace FrackSpellTimers
{
    internal sealed class EnemyChampion
    {
        internal readonly string Role;
        internal readonly string Id;
        internal readonly string Name;

        internal EnemyChampion(string role, string id, string name)
        {
            Role = role;
            Id = id;
            Name = name;
        }
    }

    internal sealed class ChampionLineup
    {
        private const string LiveEndpoint = "https://127.0.0.1:2999/liveclientdata/";
        private const string NamePrefix = "game_character_displayname_";
        private static readonly Dictionary<string, string[]> ExtraNames = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Caitlyn", new[] { "caitlin", "keitlin", "cait" } },
            { "Renekton", new[] { "renek" } },
            { "MonkeyKing", new[] { "wukong", "wu kong" } },
            { "Nunu", new[] { "nunu", "nunu y willump", "nunu and willump" } },
            { "Chogath", new[] { "cho", "cho gat" } },
        };

        internal static readonly ChampionLineup Empty = new ChampionLineup(new EnemyChampion[0]);
        private readonly Dictionary<string, EnemyChampion> roles;
        private readonly Dictionary<string, string> aliases;
        internal readonly string Signature;
        internal IEnumerable<string> Aliases { get { return aliases.Where(pair => pair.Value != null).Select(pair => pair.Key); } }
        internal IEnumerable<EnemyChampion> Champions { get { return roles.Values; } }
        internal bool IsComplete { get { return roles.Count == 5; } }

        private ChampionLineup(EnemyChampion[] champions)
        {
            roles = champions.ToDictionary(champion => champion.Role);
            Signature = string.Join("|", champions.OrderBy(champion => champion.Role)
                .Select(champion => champion.Role + ":" + champion.Id + ":" + champion.Name));
            aliases = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var champion in champions)
            {
                string[] extras;
                var names = new[] { champion.Name, champion.Id };
                if (ExtraNames.TryGetValue(champion.Id, out extras)) names = names.Concat(extras).ToArray();
                foreach (string name in names.Select(AliasOf).Where(name => name.Length > 0))
                {
                    AddAlias(name, champion.Role);
                    AddAlias(name.Replace(" ", ""), champion.Role);
                }
            }
        }

        private void AddAlias(string alias, string role)
        {
            string previous;
            if (!aliases.TryGetValue(alias, out previous)) aliases.Add(alias, role);
            else if (previous != role) aliases[alias] = null;
        }

        internal EnemyChampion ForRole(string role)
        {
            EnemyChampion champion;
            return roles.TryGetValue(role, out champion) ? champion : null;
        }

        internal string FindRole(string name)
        {
            string alias = AliasOf(name);
            string role;
            if (aliases.TryGetValue(alias, out role)) return role;
            return aliases.TryGetValue(alias.Replace(" ", ""), out role) ? role : null;
        }

        private static string AliasOf(string name)
        {
            return Regex.Replace(Command.Normalize(name), @"[^\p{L}\p{Nd}]+", " ").Trim();
        }

        internal static ChampionLineup ReadLive()
        {
            try
            {
                string name;
                using (var response = LiveMatchClock.LocalRequest(LiveEndpoint + "activeplayername").GetResponse())
                using (var stream = response.GetResponseStream())
                    name = (string)new DataContractJsonSerializer(typeof(string)).ReadObject(stream);
                if (string.IsNullOrWhiteSpace(name)) return null;

                using (var response = LiveMatchClock.LocalRequest(LiveEndpoint + "playerlist").GetResponse())
                using (var stream = response.GetResponseStream())
                    return Read(stream, name);
            }
            catch (WebException error) { if (error.Response != null) error.Response.Dispose(); }
            catch (IOException) { }
            catch (SerializationException) { }
            return null;
        }

        internal static ChampionLineup Read(Stream stream, string activeName)
        {
            var players = (LivePlayer[])new DataContractJsonSerializer(typeof(LivePlayer[])).ReadObject(stream);
            if (players == null || string.IsNullOrWhiteSpace(activeName)) return Empty;
            var local = players.Where(player => player != null && player.HasName(activeName)).ToArray();
            if (local.Length == 0 && activeName.IndexOf('#') < 0)
                local = players.Where(player => player != null &&
                    string.Equals(player.GameName, activeName, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (local.Length != 1) return Empty;
            string enemyTeam;
            if (local[0].Team == "ORDER") enemyTeam = "CHAOS";
            else if (local[0].Team == "CHAOS") enemyTeam = "ORDER";
            else return Empty;

            var champions = new List<EnemyChampion>();
            foreach (var lane in players.Where(player => player != null && player.Team == enemyTeam)
                .GroupBy(player => RoleOf(player.Position)).Where(lane => lane.Key != null && lane.Count() == 1))
            {
                var player = lane.Single();
                string id = player.RawChampionName ?? "";
                if (!id.StartsWith(NamePrefix, StringComparison.OrdinalIgnoreCase)) continue;
                id = id.Substring(NamePrefix.Length);
                if (!Regex.IsMatch(id, @"\A[A-Za-z][A-Za-z0-9]{0,39}\z")) continue;
                string name = string.IsNullOrWhiteSpace(player.ChampionName) ? id : player.ChampionName.Trim();
                champions.Add(new EnemyChampion(lane.Key, id, name));
            }
            return new ChampionLineup(champions.ToArray());
        }

        private static string RoleOf(string position)
        {
            switch (position)
            {
                case "TOP": return "top";
                case "JUNGLE": return "jg";
                case "MIDDLE": return "mid";
                case "BOTTOM": return "adc";
                case "UTILITY": return "supp";
                default: return null;
            }
        }

        [DataContract]
        private sealed class LivePlayer
        {
            [DataMember(Name = "riotId")] public string RiotId { get; set; }
            [DataMember(Name = "riotIdGameName")] public string GameName { get; set; }
            [DataMember(Name = "summonerName")] public string SummonerName { get; set; }
            [DataMember(Name = "team")] public string Team { get; set; }
            [DataMember(Name = "position")] public string Position { get; set; }
            [DataMember(Name = "championName")] public string ChampionName { get; set; }
            [DataMember(Name = "rawChampionName")] public string RawChampionName { get; set; }

            internal bool HasName(string name)
            {
                return string.Equals(RiotId, name, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(SummonerName, name, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
