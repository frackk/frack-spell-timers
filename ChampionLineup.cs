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
            { "Caitlyn", new[] { "caitlin", "keitlin", "cait", "keit" } },
            { "Renekton", new[] { "renek" } },
            { "MonkeyKing", new[] { "wukong", "wu kong" } },
            { "Nunu", new[] { "nunu", "nunu y willump", "nunu and willump" } },
            { "Chogath", new[] { "cho", "cho gat" } },
            { "Aatrox", new[] { "atrox", "aatroks" } },
            { "Aphelios", new[] { "afelios" } },
            { "Ashe", new[] { "ash", "asheh" } },
            { "Belveth", new[] { "bel vet" } },
            { "Blitzcrank", new[] { "blitz", "blits", "blits crank" } },
            { "Briar", new[] { "braiar" } },
            { "Cassiopeia", new[] { "casio", "casiopea" } },
            { "DrMundo", new[] { "mundo", "doctor mundo" } },
            { "Draven", new[] { "dreiven" } },
            { "Ekko", new[] { "eco" } },
            { "Ezreal", new[] { "ez", "esreal", "ezrial" } },
            { "Fiddlesticks", new[] { "fiddle", "fidel", "fidel stiks" } },
            { "Gangplank", new[] { "gang plank", "ge pe" } },
            { "Graves", new[] { "greivs" } },
            { "Hecarim", new[] { "heca" } },
            { "Hwei", new[] { "huei", "wei" } },
            { "Ivern", new[] { "aivern" } },
            { "JarvanIV", new[] { "jarvan", "yarvan", "jarvan cuarto" } },
            { "Jayce", new[] { "yeis", "yais" } },
            { "Jhin", new[] { "yin", "jin" } },
            { "Jinx", new[] { "yinx", "yinks" } },
            { "Kaisa", new[] { "caisa", "kai sa" } },
            { "Kayn", new[] { "kein", "kain" } },
            { "Khazix", new[] { "kha", "ka siks", "ka six", "kaziks" } },
            { "KSante", new[] { "kasante", "que sante" } },
            { "Leblanc", new[] { "le blan", "le blanc" } },
            { "LeeSin", new[] { "li sin", "lisín", "lee" } },
            { "Lucian", new[] { "lushian", "lushan" } },
            { "Lux", new[] { "luks" } },
            { "Malphite", new[] { "malfit", "malfait" } },
            { "Malzahar", new[] { "malza" } },
            { "MasterYi", new[] { "maestro yi", "master yi", "yi" } },
            { "MissFortune", new[] { "mis fortun", "eme efe" } },
            { "Mordekaiser", new[] { "morde", "mordekaiser" } },
            { "Morgana", new[] { "morga" } },
            { "Nautilus", new[] { "nauti", "naut" } },
            { "Nocturne", new[] { "nocturn" } },
            { "Pantheon", new[] { "panteon" } },
            { "Pyke", new[] { "paik" } },
            { "Qiyana", new[] { "kiana" } },
            { "Ryze", new[] { "rais", "raiz" } },
            { "Smolder", new[] { "esmolder" } },
            { "Swain", new[] { "suein" } },
            { "Sylas", new[] { "sailas", "silas" } },
            { "Syndra", new[] { "sindra" } },
            { "TahmKench", new[] { "tam kench", "tam" } },
            { "Thresh", new[] { "tresh", "tresch" } },
            { "Tristana", new[] { "trist" } },
            { "TwistedFate", new[] { "tuisted feit", "te efe" } },
            { "Twitch", new[] { "tuich" } },
            { "Vayne", new[] { "vein", "bein" } },
            { "Veigar", new[] { "veigar", "vaigar" } },
            { "Vi", new[] { "vai" } },
            { "Warwick", new[] { "warwik", "uarwik" } },
            { "Xayah", new[] { "saya", "zaya" } },
            { "Xerath", new[] { "serat" } },
            { "XinZhao", new[] { "sin sao", "xin", "sin chao" } },
            { "Yasuo", new[] { "yasuo", "yasúo" } },
            { "Ziggs", new[] { "sigs" } },
        };

        internal static readonly ChampionLineup Empty = new ChampionLineup(new EnemyChampion[0]);
        private readonly Dictionary<string, EnemyChampion> roles;
        private readonly Dictionary<string, string> aliases;
        private readonly Dictionary<string, string> pronunciations = new Dictionary<string, string>(StringComparer.Ordinal);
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
                string spacedId = Regex.Replace(champion.Id, @"(?<=[a-z])(?=[A-Z])", " ");
                var names = new[] { champion.Name, champion.Id, spacedId };
                if (ExtraNames.TryGetValue(champion.Id, out extras)) names = names.Concat(extras).ToArray();
                foreach (string name in names.Select(AliasOf).Where(name => name.Length > 0))
                {
                    AddAlias(aliases, name, champion.Role);
                    AddAlias(aliases, name.Replace(" ", ""), champion.Role);
                    string pronunciation = SpokenKey(name);
                    if (pronunciation.Length >= 4) AddAlias(pronunciations, pronunciation, champion.Role);
                }
            }
        }

        private static void AddAlias(Dictionary<string, string> index, string alias, string role)
        {
            string previous;
            if (!index.TryGetValue(alias, out previous)) index.Add(alias, role);
            else if (previous != role) index[alias] = null;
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
            if (aliases.TryGetValue(alias.Replace(" ", ""), out role)) return role;
            return pronunciations.TryGetValue(SpokenKey(alias), out role) ? role : null;
        }

        private static string SpokenKey(string alias)
        {
            string key = alias.Replace(" ", "").Replace("ph", "f").Replace("ch", "č")
                .Replace("h", "").Replace("que", "ke").Replace("qui", "ki")
                .Replace("ce", "se").Replace("ci", "si").Replace("c", "k")
                .Replace("z", "s").Replace("v", "b").Replace("x", "ks").Replace("ll", "y");
            return Regex.Replace(key, @"([bdfgklmnprst])\1+", "$1");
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
