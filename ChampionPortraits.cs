using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace FrackSpellTimers
{
    internal static class ChampionPortraits
    {
        private const string DataDragon = "https://ddragon.leagueoflegends.com/";
        private const string BaseVersion = "16.23.1";
        private static readonly Lazy<string> Version = new Lazy<string>(ReadVersion);
        private static readonly Lazy<Dictionary<string, Asset>> Catalog = new Lazy<Dictionary<string, Asset>>(ReadCatalog);
        private static readonly string Cache = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlashVoz", "champion-icons");

        internal static Dictionary<string, byte[]> Load(ChampionLineup lineup)
        {
            var portraits = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var installed = new Lazy<InstalledPortrait[]>(() => LeagueClient.ReadClient("/lol-game-data/assets/v1/champion-summary.json",
                reader => (InstalledPortrait[])new DataContractJsonSerializer(typeof(InstalledPortrait[])).ReadObject(reader)));
            foreach (EnemyChampion champion in lineup.Champions)
            {
                if (portraits.ContainsKey(champion.Id)) continue;
                byte[] image = Read(champion.Id, installed);
                if (image != null) portraits.Add(champion.Id, image);
            }
            return portraits;
        }

        private static byte[] Read(string id, Lazy<InstalledPortrait[]> installed)
        {
            string file = Path.Combine(Cache, id + ".png");
            try { if (File.Exists(file)) return File.ReadAllBytes(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            byte[] data = ReadInstalled(id, installed.Value) ?? ReadDataDragon(id);
            if (data == null) return null;
            try
            {
                Directory.CreateDirectory(Cache);
                File.WriteAllBytes(file, data);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return data;
        }

        private static byte[] ReadInstalled(string id, InstalledPortrait[] portraits)
        {
            if (portraits == null) return null;
            foreach (var portrait in portraits)
                if (portrait != null && string.Equals(id, portrait.Alias, StringComparison.OrdinalIgnoreCase) &&
                    portrait.Path != null && Regex.IsMatch(portrait.Path, @"\A/lol-game-data/assets/v1/champion-icons/[0-9]+\.png\z"))
                    return LeagueClient.ReadClient(portrait.Path, ReadImage);
            return null;
        }

        private static byte[] ReadDataDragon(string id)
        {
            Asset asset;
            string name = Catalog.Value.TryGetValue(id, out asset) && asset != null ? asset.Id : id;
            if (name == null || !Regex.IsMatch(name, @"\A[A-Za-z][A-Za-z0-9]{0,39}\z")) return null;
            return Get("cdn/" + Version.Value + "/img/champion/" + name + ".png", ReadImage);
        }

        private static byte[] ReadImage(Stream stream)
        {
            var chunk = new byte[8192];
            using (var buffer = new MemoryStream())
            {
                int bytes;
                while ((bytes = stream.Read(chunk, 0, chunk.Length)) > 0 && buffer.Length + bytes <= 262144)
                    buffer.Write(chunk, 0, bytes);
                if (bytes != 0 || buffer.Length < 8) return null;
                byte[] data = buffer.ToArray();
                return data[0] == 137 && data[1] == 80 && data[2] == 78 && data[3] == 71 ? data : null;
            }
        }

        private static string ReadVersion()
        {
            var versions = Get("api/versions.json",
                reader => (string[])new DataContractJsonSerializer(typeof(string[])).ReadObject(reader));
            return versions != null && versions.Length > 0 && versions[0] != null &&
                Regex.IsMatch(versions[0], @"\A[0-9]+\.[0-9]+\.[0-9]+\z")
                ? versions[0] : BaseVersion;
        }

        private static Dictionary<string, Asset> ReadCatalog()
        {
            var catalog = Get("cdn/" + Version.Value + "/data/es_MX/champion.json", reader =>
            {
                var serializer = new DataContractJsonSerializer(typeof(AssetCatalog),
                    new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
                return (AssetCatalog)serializer.ReadObject(reader);
            });
            return catalog == null || catalog.Data == null ? new Dictionary<string, Asset>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, Asset>(catalog.Data, StringComparer.OrdinalIgnoreCase);
        }

        private static T Get<T>(string path, Func<Stream, T> read) where T : class
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(DataDragon + path);
                request.AllowAutoRedirect = false;
                request.Timeout = 2500;
                request.ReadWriteTimeout = 2500;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var stream = response.GetResponseStream())
                    return response.StatusCode == HttpStatusCode.OK ? read(stream) : null;
            }
            catch (WebException error) { if (error.Response != null) error.Response.Dispose(); }
            catch (IOException) { }
            catch (SerializationException) { }
            return null;
        }

        [DataContract]
        private sealed class AssetCatalog
        {
            [DataMember(Name = "data")] public Dictionary<string, Asset> Data { get; set; }
        }

        [DataContract]
        private sealed class Asset
        {
            [DataMember(Name = "id")] public string Id { get; set; }
        }

        [DataContract]
        private sealed class InstalledPortrait
        {
            [DataMember(Name = "alias")] public string Alias { get; set; }
            [DataMember(Name = "squarePortraitPath")] public string Path { get; set; }
        }
    }
}
