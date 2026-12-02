using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace FrackSpellTimers
{
    internal sealed class MatchClock
    {
        private TimeSpan? gameTime;
        private TimeSpan anchor;
        private bool liveAdvancing;
        internal bool IsManual { get; private set; }

        internal TimeSpan? Current(TimeSpan elapsed)
        {
            if (IsManual) return gameTime + (elapsed - anchor);
            if (!liveAdvancing) return gameTime;
            return gameTime + TimeSpan.FromSeconds(Math.Min(1, Math.Max(0, (elapsed - anchor).TotalSeconds)));
        }

        internal TimeSpan? Confirmed(TimeSpan elapsed) { return IsManual ? Current(elapsed) : gameTime; }

        internal void SetManual(TimeSpan current, TimeSpan elapsed)
        {
            gameTime = current;
            anchor = elapsed;
            IsManual = true;
        }

        internal bool SetLive(TimeSpan current, TimeSpan elapsed)
        {
            bool restarted = gameTime.HasValue && !IsManual && gameTime.Value - current > TimeSpan.FromSeconds(5);
            liveAdvancing = restarted || !gameTime.HasValue || IsManual || current > gameTime.Value;
            gameTime = current;
            anchor = elapsed;
            IsManual = false;
            return restarted;
        }

        internal void FreezeLive() { liveAdvancing = false; }

        internal void Clear()
        {
            gameTime = null;
            IsManual = false;
            liveAdvancing = false;
        }

        internal static bool TryParse(string text, out TimeSpan time)
        {
            Match match = Regex.Match(text.Trim(), @"^([0-9]{1,3}):([0-5][0-9])$");
            time = match.Success ? TimeSpan.FromSeconds(int.Parse(match.Groups[1].Value) * 60 + int.Parse(match.Groups[2].Value)) : TimeSpan.Zero;
            return match.Success;
        }

        internal static string Format(int seconds)
        {
            return (seconds / 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }

    internal static class LiveMatchClock
    {
        private const string Endpoint = "https://127.0.0.1:2999/liveclientdata/gamestats";
        // CA pública que Riot incluye en League Director.
        private static readonly byte[] RiotRoot = Convert.FromBase64String("MIIEIDCCAwgCCQDJC+QAdVx4UDANBgkqhkiG9w0BAQUFADCB0TELMAkGA1UEBhMCVVMxEzARBgNVBAgTCkNhbGlmb3JuaWExFTATBgNVBAcTDFNhbnRhIE1vbmljYTETMBEGA1UEChMKUmlvdCBHYW1lczEdMBsGA1UECxMUTG9MIEdhbWUgRW5naW5lZXJpbmcxMzAxBgNVBAMTKkxvTCBHYW1lIEVuZ2luZWVyaW5nIENlcnRpZmljYXRlIEF1dGhvcml0eTEtMCsGCSqGSIb3DQEJARYeZ2FtZXRlY2hub2xvZ2llc0ByaW90Z2FtZXMuY29tMB4XDTEzMTIwNDAwNDgzOVoXDTQzMTEyNzAwNDgzOVowgdExCzAJBgNVBAYTAlVTMRMwEQYDVQQIEwpDYWxpZm9ybmlhMRUwEwYDVQQHEwxTYW50YSBNb25pY2ExEzARBgNVBAoTClJpb3QgR2FtZXMxHTAbBgNVBAsTFExvTCBHYW1lIEVuZ2luZWVyaW5nMTMwMQYDVQQDEypMb0wgR2FtZSBFbmdpbmVlcmluZyBDZXJ0aWZpY2F0ZSBBdXRob3JpdHkxLTArBgkqhkiG9w0BCQEWHmdhbWV0ZWNobm9sb2dpZXNAcmlvdGdhbWVzLmNvbTCCASIwDQYJKoZIhvcNAQEBBQADggEPADCCAQoCggEBAKoJemF/6PNG3GRJGbjzImTdOo1OJRDI7noRwJgDqkaJFkwv0X8aPUGbZSUzUO23cQcCgpYj21ygzKu5dtCN2EcQVVpNtyPuM2V4eEGr1woodzALtufL3Nlyh6g5jKKuDIfeUBHvJNyQf2h3Uha16lnrXmz9o9wsX/jf+jUAljBJqsMeACOpXfuZy+YKUCxSPOZaYTLCy+0GQfiT431pJHBQlrXAUwzOmaJPQ7M6mLfsnpHibSkxUfMfHROaYCZ/sbWKl3lrZA9DbwaKKfS1Iw0ucAeDudyuqb4JntGU/W0aboKA0c3YB02mxAM4oDnqseuKV/CX8SQAiaXnYotuNXMCAwEAATANBgkqhkiG9w0BAQUFAAOCAQEAf3KPmddqEqqC8iLslcd0euC4F5+USp9YsrZ3WuOzHqVxTtX3hR1scdlDXNvrsebQZUqwGdZGMS16ln3kWObw7BbhU89tDNCN7Lt/IjT4MGRYRE+TmRc5EeIXxHkQ78bQqbmAI3GsW+7kJsoOq3DdeE+M+BUJrhWorsAQCgUyZO166SAtKXKLIcxa+ddC49NvMQPJyzm3V+2b1roPSvD2WV8gRYUnGmy/N0+u6ANq5EsbhZ548zZc+BI4upsWChTLyxt2RxR7+uGlS1+5EcGfKZ+g024k/J32XP4hdho7WYAS2xMiV83CfLR/MNi8oSMaVQTdKD8cpgiWJk3LXWehWA==");
        private static readonly RemoteCertificateValidationCallback Validate = ValidateCertificate;

        internal static MatchObservation Observe(bool needsLineup, TimeSpan? previousTime)
        {
            bool trustFailed;
            TimeSpan? time = Read(out trustFailed);
            if (time.HasValue)
            {
                bool check = needsLineup || previousTime - time > TimeSpan.FromSeconds(5);
                return new MatchObservation(time, LeaguePhase.InGame, false, check, check ? ChampionLineup.ReadLive() : null);
            }
            return new MatchObservation(null, LeagueClient.ReadPhase(), trustFailed);
        }

        private static TimeSpan? Read(out bool trustFailed)
        {
            trustFailed = false;
            var request = LocalRequest(Endpoint);
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var stream = response.GetResponseStream())
                    return response.StatusCode == HttpStatusCode.OK ? ReadTime(stream) : null;
            }
            catch (WebException error)
            {
                trustFailed = error.Status == WebExceptionStatus.TrustFailure || error.Status == WebExceptionStatus.SecureChannelFailure;
                if (error.Response != null) error.Response.Dispose();
                return null;
            }
            catch (IOException) { return null; }
            catch (SerializationException) { return null; }
        }

        internal static HttpWebRequest LocalRequest(string url)
        {
            var uri = new Uri(url);
            if (uri.Scheme != Uri.UriSchemeHttps || uri.Host != "127.0.0.1") throw new ArgumentException("La API de LoL es local.");
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.Proxy = null;
            request.AllowAutoRedirect = false;
            request.Timeout = 1000;
            request.ReadWriteTimeout = 1000;
            request.ServerCertificateValidationCallback = Validate;
            return request;
        }

        internal static TimeSpan? ReadTime(Stream stream)
        {
            var serializer = new DataContractJsonSerializer(typeof(GameStats));
            var stats = (GameStats)serializer.ReadObject(stream);
            if (stats == null || double.IsNaN(stats.GameTime) || double.IsInfinity(stats.GameTime) || stats.GameTime > 86400) return null;
            return stats.GameTime < 0 ? (TimeSpan?)null : TimeSpan.FromSeconds(stats.GameTime);
        }

        private static bool ValidateCertificate(object sender, X509Certificate certificate, X509Chain supplied, SslPolicyErrors errors)
        {
            if (certificate == null) return false;
            using (var leaf = new X509Certificate2(certificate))
            using (var root = new X509Certificate2(RiotRoot))
            using (var chain = new X509Chain())
            {
                chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                chain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority;
                chain.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromMilliseconds(300);
                chain.ChainPolicy.ExtraStore.Add(root);
                if (supplied != null)
                    foreach (X509ChainElement item in supplied.ChainElements)
                        chain.ChainPolicy.ExtraStore.Add(item.Certificate);

                // El cliente puede usar un nombre distinto de 127.0.0.1. La conexión queda limitada a la CA fijada.
                return chain.Build(leaf) && chain.ChainElements[chain.ChainElements.Count - 1].Certificate.RawData.SequenceEqual(RiotRoot);
            }
        }

        [DataContract]
        private sealed class GameStats
        {
            [DataMember(Name = "gameTime", IsRequired = true)]
            public double GameTime { get; set; }
        }
    }
}
