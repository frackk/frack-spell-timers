using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace FrackSpellTimers
{
    internal static class Checks
    {
        internal static int Run(string path)
        {
            using (var log = File.CreateText(path))
            {
                try
                {
                    Expect("13:22 jungla", "18:22jg");
                    Expect("15:22 mid", "20:22mid");
                    Expect("9:58 soporte ignición", "12:58supp ignite");
                    Expect("0:05 bot barrera", "03:05adc barrier");
                    Expect("3 09 A de Ce curación", "07:09adc heal");
                    Expect("15:29 AD carry", "20:29adc");
                    Expect("15:29 ADC", "20:29adc");
                    Expect("15:27 support", "20:27supp");
                    Expect("15:27 sup", "20:27supp");
                    Expect("15 support", "20:00supp");
                    Expect("4 jungla", "09:00jg");
                    Expect("15 adc ignite", "18:00adc ignite");
                    Expect("11:55 mid fantasma", "15:55mid ghost");
                    Expect("11:55 top extenuar", "15:55top exhaust");
                    Expect("11:55 supp limpiar", "15:55supp cleanse");
                    Expect("12:53 jungla flash", "17:07jg", 18);
                    Expect("25:12 top teleport", "28:42-31:42top tp");
                    Expect("25:12 top teleport", "31:42top tp", 0, Teleport.TopQuest, 18);
                    Expect("25:12 top teleport", "28:42top tp", 0, Teleport.TopUpgraded, 18);
                    Expect("25:12 top teleport", "29:22top tp", 0, Teleport.TopUpgraded, 6);
                    Expect("25:12 mid tp", "29:12-30:42mid tp", 0, Teleport.TopQuest);
                    Expect("25:12 mid tp", "29:12mid tp", 0, Teleport.Auto, 18);
                    Expect("05:18 mid tp", "10:18mid tp");
                    Expect("09:59 mid tp", "14:00-14:59mid tp");
                    Expect("09:59 mid tp", "14:00mid tp", 0, Teleport.Picked, 10);
                    Reject("12:60 jungla");
                    Reject("12:53");
                    Reject("15: support");
                    Reject("12:53 jungla smite");
                    Reject("12:53 jungla flash extra");
                    log.WriteLine("OK: 30 casos de entradas y cooldowns.");

                    CheckActiveTimings();
                    log.WriteLine("OK: acumulación, vencimientos individuales, reemplazos y reinicio de lista.");

                    CheckMatchClock();
                    log.WriteLine("OK: reloj manual, muestra del reloj de LoL y aviso registrado 40 s después.");
                    CheckLeagueClient();
                    log.WriteLine("OK: conexión local y fases de LoL.");
                    CheckVoiceSyntax();
                    CheckVoiceAudio();
                    CheckVoiceChoices();
                    log.WriteLine("OK: señal PCM suave, saturación, márgenes de audio y resolución de lecturas dudosas.");
                    log.WriteLine("OK: 6.000 tiempos con cardinales, dígitos y orden invertido.");
                    ChampionLineup lineup = CheckLineup();
                    var rivals = DictationLineup();
                    CheckChampion("Nidalee, ocho veintidós.", rivals, "jg", "13:22jg", 8, 22);
                    CheckChampion("8:15, Malzahar.", rivals, "supp", "13:15supp", 8, 15);
                    CheckChampion("Sup ocho quince support", rivals, "supp", "13:15supp", 8, 15);
                    CheckChampion("Malzahar veintiocho quince", rivals, "supp", "33:15supp", 28, 15);
                    CheckChampion("tres diez sup", rivals, "supp", "08:10supp", 3, 10);
                    CheckChampion("Tres días sub.", rivals, "supp", "08:10supp", 3, 10);
                    CheckChampion("Malzahar ochoquince", rivals, "supp", "13:15supp", 8, 15);
                    Command conflict;
                    if (VoiceSyntax.TryParse("jungla ocho quince support", rivals, out conflict))
                        throw new InvalidOperationException("Se aceptaron dos roles en conflicto.");
                    log.WriteLine("OK: transcripción hasta lista activa, puntuación y roles repetidos.");
                    log.WriteLine("OK: posiciones rivales, nombres de campeones, compañeros excluidos y roles incompletos.");
                    CheckTyping();
                    log.WriteLine("OK: timings completos con teclas del teclado activo, con y sin Bloq Mayús.");

                    CheckHotkeys();
                    log.WriteLine("OK: letras, números, teclado numérico, modificadores y teclas de función.");

                    CheckWindow();
                    CheckPortraitCard(lineup);
                    log.WriteLine("OK: ventana, tarjetas con retrato y separación del selector de Teleport.");
                    CheckMedia(log);

                    var clock = Stopwatch.StartNew();
                    Voice.CreateGrammar(CultureInfo.GetCultureInfo("es-ES"));
                    Voice.CreateGrammar(CultureInfo.GetCultureInfo("es-ES"), lineup);
                    log.WriteLine("OK: gramática de voz compilada en {0} ms.", clock.ElapsedMilliseconds);

                    Voice engine = null;
                    try { engine = new Voice(); }
                    catch (InvalidOperationException error) { log.WriteLine("Voz pendiente en este entorno: " + error.Message); }
                    if (engine != null)
                    {
                        using (engine)
                        {
                            CheckUtterance(engine.Emulate("quince support"), 15, 0, "supp", "flash");
                            CheckUtterance(engine.Emulate("trece veintidós jungla"), 13, 22, "jg", "flash");
                            CheckUtterance(engine.Emulate("quince support ignite"), 15, 0, "supp", "ignite");
                            CheckUtterance(engine.Emulate("quince treinta de carry"), 15, 30, "adc", "flash");
                            CheckUtterance(engine.Emulate("once veinte jungla"), 11, 20, "jg", "flash");
                            CheckUtterance(engine.Emulate("once treinta jungla"), 11, 30, "jg", "flash");
                            CheckUtterance(engine.Emulate("minuto tres once jungla"), 3, 11, "jg", "flash");
                            CheckUtterance(engine.Emulate("a de carry quince veinte"), 15, 20, "adc", "flash");
                            CheckUtterance(engine.Emulate("keitlin quince veinte", lineup), 15, 20, "adc", "flash");
                            CheckUtterance(engine.Emulate("quince veinte renekton", lineup), 15, 20, "top", "flash");
                            CheckSpokenAudio(engine, lineup, log);
                        }
                        log.WriteLine("OK: comandos de voz emulados con y sin segundos.");
                    }
                    return 0;
                }
                catch (Exception error)
                {
                    log.WriteLine(error);
                    return 1;
                }
            }
        }

        private static void CheckMedia(TextWriter log)
        {
            string media = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Media");
            if (!Directory.Exists(media)) return;

            int audioCount = 0;
            string sounds = Path.Combine(media, "Sounds");
            if (Directory.Exists(sounds))
                foreach (string path in Directory.GetFiles(sounds, "*.wav"))
                {
                    if (!Feedback.ApplyGain(File.ReadAllBytes(path), 0.2))
                        throw new InvalidOperationException("Muestra WAV inválida: " + Path.GetFileName(path));
                    audioCount++;
                }

            int iconCount = 0;
            string roles = Path.Combine(media, "Roles");
            if (Directory.Exists(roles))
                foreach (string path in Directory.GetFiles(roles, "*.png"))
                    using (var icon = new Bitmap(path)) { iconCount++; }

            log.WriteLine("OK: {0} sonidos WAV y {1} iconos PNG locales.", audioCount, iconCount);
        }

        private static void CheckActiveTimings()
        {
            var timings = new ActiveTimings();
            Track(timings, "13:22 jungla", 0);
            Track(timings, "15:27 support", 125);
            Track(timings, "15:29 AD carry", 127);
            Equal(timings.Text, "18:22jg, 20:27supp, 20:29adc");
            string spell;
            Equal(timings.Countdown("jg", null, out spell), "?");
            Equal(timings.Countdown("top", TimeSpan.FromSeconds(127), out spell), "—");
            Equal(spell, "");
            Equal(timings.Countdown("jg", TimeSpan.FromSeconds(1101.5), out spell), "00:01");
            Equal(spell, "flash");
            timings.Expire(TimeSpan.FromSeconds(1101.999));
            Equal(timings.Text, "18:22jg, 20:27supp, 20:29adc");
            timings.Expire(TimeSpan.FromSeconds(1102));
            Equal(timings.Text, "20:27supp, 20:29adc");
            Equal(timings.Countdown("jg", TimeSpan.FromSeconds(1102), out spell), "—");
            Equal(timings.Countdown("adc", TimeSpan.FromSeconds(1102), out spell), "02:07");
            timings.Expire(TimeSpan.FromSeconds(1227));
            Equal(timings.Text, "20:29adc");
            timings.Expire(TimeSpan.FromSeconds(1229));
            Equal(timings.Text, "");

            Track(timings, "25:12 top tp", 450);
            Track(timings, "25:16 top", 454);
            Track(timings, "25:18 top destello", 456);
            Track(timings, "25:17 top destello", 460);
            Equal(timings.Text, "28:42-31:42top tp, 30:18top");
            Equal(timings.Countdown("top", TimeSpan.FromSeconds(1562), out spell), "04:16");
            Equal(spell, "flash");
            timings.Expire(TimeSpan.FromSeconds(1817));
            Equal(timings.Text, "28:42-31:42top tp, 30:18top");
            timings.Expire(TimeSpan.FromSeconds(1818));
            Equal(timings.Text, "28:42-31:42top tp");
            Equal(timings.Countdown("top", TimeSpan.FromSeconds(1818), out spell), "01:24");
            Equal(spell, "tp");
            timings.Expire(TimeSpan.FromSeconds(1902));
            Equal(timings.Text, "");

            Track(timings, "08:00 top barrera", 880);
            timings.Clear();
            Equal(timings.Text, "");
            if (timings.Count != 0) throw new InvalidOperationException("La lista no se reinició.");
        }

        private static void CheckMatchClock()
        {
            var clock = new MatchClock();
            var timings = new ActiveTimings();
            TimeSpan anchor;
            if (!MatchClock.TryParse("14:02", out anchor) || anchor.TotalSeconds != 842)
                throw new InvalidOperationException("No se pudo leer el reloj manual.");
            TimeSpan unused;
            if (MatchClock.TryParse("14:60", out unused)) throw new InvalidOperationException("Se aceptó un segundo inválido.");

            var reportedAt = TimeSpan.FromSeconds(50);
            clock.SetManual(anchor, reportedAt);
            Track(timings, "13:22 jungla", reportedAt.TotalSeconds);
            string spell;
            Equal(timings.Text, "18:22jg");
            Equal(timings.Countdown("jg", clock.Current(reportedAt), out spell), "04:20");
            TimeSpan? atExpiry = clock.Current(reportedAt + TimeSpan.FromSeconds(260));
            if (!atExpiry.HasValue || !timings.Expire(atExpiry.Value)) throw new InvalidOperationException("El Flash no venció en 18:22.");

            TimeSpan? observed;
            using (var data = new MemoryStream(Encoding.UTF8.GetBytes("{\"gameMode\":\"CLASSIC\",\"gameTime\":842.25,\"mapNumber\":11}")))
                observed = LiveMatchClock.ReadTime(data);
            if (observed != TimeSpan.FromSeconds(842.25)) throw new InvalidOperationException("No se leyó gameTime.");
            if (clock.SetLive(observed.Value, reportedAt)) throw new InvalidOperationException("Se perdió la partida al pasar de manual a automático.");
            if (clock.Current(reportedAt + TimeSpan.FromSeconds(3)) != observed + TimeSpan.FromSeconds(1) ||
                clock.Confirmed(reportedAt + TimeSpan.FromSeconds(3)) != observed)
                throw new InvalidOperationException("La estimación avanzó más de lo previsto o adelantó el vencimiento confirmado.");
            clock.SetLive(observed.Value, reportedAt + TimeSpan.FromSeconds(1));
            if (clock.Current(reportedAt + TimeSpan.FromSeconds(2)) != observed) throw new InvalidOperationException("El reloj avanzó durante una pausa.");
            if (!clock.SetLive(TimeSpan.FromSeconds(3), reportedAt + TimeSpan.FromSeconds(3)))
                throw new InvalidOperationException("No se detectó el reinicio del reloj.");
            clock.FreezeLive();
            if (clock.Current(reportedAt + TimeSpan.FromSeconds(4)) != TimeSpan.FromSeconds(3))
                throw new InvalidOperationException("El reloj avanzó sin conexión.");
            clock.Clear();
            if (clock.Current(reportedAt).HasValue) throw new InvalidOperationException("El reloj conservó un tiempo anterior.");
        }

        private static void CheckLeagueClient()
        {
            int port;
            string password;
            if (!LeagueClient.ParseConnection("LeagueClient:1300:54711:ejemplo:https", out port, out password) || port != 54711 || password != "ejemplo")
                throw new InvalidOperationException("El formato local válido no se pudo leer.");
            if (LeagueClient.ParseConnection("RiotClientServices:1300:54711:ejemplo:https", out port, out password) ||
                LeagueClient.ParseConnection("LeagueClient:1300:70000:ejemplo:https", out port, out password) ||
                LeagueClient.ParseConnection("LeagueClient:1300:54711:ejemplo:http", out port, out password))
                throw new InvalidOperationException("Se aceptó una conexión local inválida.");
            if (LeagueClient.PhaseOf("ChampSelect") != LeaguePhase.Draft || LeagueClient.PhaseOf("GameStart") != LeaguePhase.Loading ||
                LeagueClient.PhaseOf("InProgress") != LeaguePhase.InGame || LeagueClient.PhaseOf("EndOfGame") != LeaguePhase.Ended)
                throw new InvalidOperationException("Una fase del cliente quedó mal identificada.");
            using (var data = new MemoryStream(Encoding.UTF8.GetBytes("{\"gameTime\":-0.5}")))
                if (LiveMatchClock.ReadTime(data).HasValue) throw new InvalidOperationException("Se inició el reloj antes del minuto cero.");
        }

        private static void CheckVoiceSyntax()
        {
            var forms = VoiceSyntax.NumberForms(100);
            for (int minute = 0; minute < 100; minute++)
                for (int second = 0; second < 60; second++)
                {
                    CheckSpoken(forms[2 * minute] + " " + forms[2 * second] + " jungla", minute, second, "jg");
                    CheckSpoken("ad carry " + forms[2 * minute] + " " + forms[2 * second], minute, second, "adc");
                    CheckSpoken(forms[2 * minute + 1] + " " + forms[2 * second + 1] + " top", minute, second, "top");
                }

            CheckSpoken("15 30 jungla", 15, 30, "jg");
            CheckSpoken("1530 mid", 15, 30, "mid");
            CheckSpoken("quince treinta de carry", 15, 30, "adc");
            CheckSpoken("once veinte jungla", 11, 20, "jg");
            CheckSpoken("11 30 yungla.", 11, 30, "jg");
            CheckSpoken("minuto once y diez mit", 11, 10, "mid");
            CheckSpoken("uno uno tres cero jungla", 11, 30, "jg");
            CheckSpoken("once cero uno a de ce", 11, 1, "adc");
            CheckSpoken("once con un segundo jungla", 11, 1, "jg");
            CheckSpoken("veintidós soporte", 22, 0, "supp");
            CheckSpoken("treinta y uno con cincuenta y nueve top te pe", 31, 59, "top", "tp");
            CheckSpoken("minuto tres once jungla", 3, 11, "jg");
            CheckSpoken("minuto tres uno uno jungla", 3, 11, "jg");
            CheckSpoken("jungla 311", 3, 11, "jg");
            CheckSpoken("mid tres minutos con once segundos ignite", 3, 11, "mid", "ignite");
            CheckSpoken("15:20 AD carry", 15, 20, "adc");
            CheckSpoken("AD carry 15:20", 15, 20, "adc");
            CheckSpoken("top 15:20 te pe", 15, 20, "top", "tp");
            CheckSpoken("tres cuatro jungla", 3, 4, "jg");
            CheckSpoken("tres minutos y un segundo jungla", 3, 1, "jg");
            CheckSpoken("al minuto tres cero cuatro mid lein", 3, 4, "mid");
            CheckSpoken("veintiún minutos y nueve segundos a de se", 21, 9, "adc");
            CheckSpoken("top 3,04", 3, 4, "top");
            CheckSpoken("3.11 jungla", 3, 11, "jg");
            Command invalid;
            if (VoiceSyntax.TryParse("once sesenta jungla", out invalid) ||
                VoiceSyntax.TryParse("once veinte cualquier cosa", out invalid) ||
                VoiceSyntax.TryParse("top flash 15:20 ignite", out invalid))
                throw new InvalidOperationException("Se aceptó un dictado inválido.");
        }

        private static void CheckVoiceAudio()
        {
            if (SpeechAudio.Prepare(new byte[32000]).Length != 0)
                throw new InvalidOperationException("Se aceptó audio en silencio.");
            foreach (int amplitude in new[] { 120, 1800, 32767 })
            {
                var pcm = new byte[Microphone.SampleRate];
                for (int i = 0; i < pcm.Length / 2; i++)
                {
                    short sample = (short)(amplitude * Math.Sin(i * 2 * Math.PI * 440 / Microphone.SampleRate));
                    pcm[2 * i] = (byte)sample;
                    pcm[2 * i + 1] = (byte)(sample >> 8);
                }
                var processed = SpeechAudio.Prepare(pcm);
                int start = 2 * SpeechAudio.Lead;
                if (processed.Length < start + pcm.Length + 2 || processed[start - 1] != 0 || processed[start + pcm.Length] != 0)
                    throw new InvalidOperationException("Falta margen para el principio o el final de la frase.");
                int peak = 0;
                for (int i = start; i < start + pcm.Length; i += 2)
                    peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(processed, i)));
                if (peak < amplitude * 0.85 || peak > 32767 || (amplitude < 500 && peak < amplitude * 2))
                    throw new InvalidOperationException("Se perdió nivel de voz o se recortó la señal.");
            }
        }

        private static void CheckVoiceChoices()
        {
            var correct = new Command(3, 11, "jg", "flash");
            var later = new Command(31, 1, "jg", "flash");
            var choices = new VoiceChoices(null);
            choices.Add(correct, 0.58f, false);
            choices.Add(later, 0.60f, false);
            if (choices.Resolve() != null) throw new InvalidOperationException("Se aceptó un tiempo ambiguo.");
            choices.Add(correct, 0.56f, true);
            if (choices.Resolve() != correct) throw new InvalidOperationException("Se ignoró el segundo reconocimiento.");
            choices = new VoiceChoices(TimeSpan.FromMinutes(4));
            choices.Add(correct, 0.58f, false);
            choices.Add(later, 0.60f, false);
            if (choices.Resolve() != correct) throw new InvalidOperationException("Falló el desempate con el reloj de partida.");
        }

        private static void CheckSpokenAudio(Voice engine, ChampionLineup lineup, TextWriter log)
        {
            using (var synth = new System.Speech.Synthesis.SpeechSynthesizer())
            {
                System.Speech.Synthesis.InstalledVoice speaker = null;
                foreach (var item in synth.GetInstalledVoices())
                    if (item.Enabled && item.VoiceInfo.Culture.TwoLetterISOLanguageName == "es") { speaker = item; break; }
                if (speaker == null) { log.WriteLine("Audio de voz pendiente: falta una voz de síntesis en español."); return; }
                synth.SelectVoice(speaker.VoiceInfo.Name);
                var format = new System.Speech.AudioFormat.SpeechAudioFormatInfo(Microphone.SampleRate,
                    System.Speech.AudioFormat.AudioBitsPerSample.Sixteen, System.Speech.AudioFormat.AudioChannel.Mono);
                int passed = 0, total = 0;
                foreach (int rate in new[] { 1, 5 })
                {
                    synth.Rate = rate;
                    foreach (string phrase in new[] { "tres cuatro jungla", "tres once jungla", "quince veinte medio", "keitlin quince veinte", "renekton tres siete" })
                    {
                        Command expected;
                        if (!VoiceSyntax.TryParse(phrase, lineup, out expected)) throw new InvalidOperationException(phrase);
                        using (var audio = new MemoryStream())
                        {
                            synth.SetOutputToAudioStream(audio, format);
                            synth.Speak(phrase);
                            synth.SetOutputToNull();
                            var heard = engine.Recognize(audio.ToArray(), lineup);
                            total++;
                            if (heard != null && heard.UsedAt == expected.UsedAt && heard.Role == expected.Role && heard.Spell == expected.Spell)
                                passed++;
                            else log.WriteLine("Revisar audio (velocidad {0}): {1}", rate, phrase);
                        }
                    }
                }
                log.WriteLine("Audio en español con {0}, velocidad normal y rápida: {1}/{2} correctos.", speaker.VoiceInfo.Name, passed, total);
            }
        }

        private static ChampionLineup DictationLineup()
        {
            return ReadLineup(new[] {
                Player("Fran#TEST", "ORDER", "TOP", "Ashe", "Ashe"),
                Player("JG#TEST", "CHAOS", "JUNGLE", "Nidalee", "Nidalee"),
                Player("Sup#TEST", "CHAOS", "UTILITY", "Malzahar", "Malzahar")
            }, "Fran#TEST");
        }

        internal static int CheckDictation(string folder, string report)
        {
            using (var log = File.CreateText(report))
            {
                try
                {
                    var token = System.Threading.CancellationToken.None;
                    var engine = new WhisperVoice(WhisperFiles.Prepare(log.WriteLine, token), token);
                    var rivals = DictationLineup();
                    int failed = 0;
                    foreach (string speed in new[] { "normal", "rapido" })
                    foreach (string test in new[] { "08-15-supp", "28-15-supp", "03-10-supp", "08-22-jg" })
                    {
                        var fields = test.Split('-');
                        string name = speed + "-" + test;
                        var result = engine.Recognize(File.ReadAllBytes(Path.Combine(folder, name + ".pcm")), rivals, null);
                        bool ok = result != null && result.Minute == int.Parse(fields[0]) && result.Second == int.Parse(fields[1])
                            && result.Role == fields[2] && result.Spell == "flash";
                        if (!ok) failed++;
                        log.WriteLine("{0} {1}: {2}", ok ? "OK" : "ERROR", name, engine.Status);
                    }
                    return failed == 0 ? 0 : 1;
                }
                catch (Exception error) { log.WriteLine(error); return 1; }
            }
        }

        private static ChampionLineup CheckLineup()
        {
            var players = new[]
            {
                Player("Fran#TEST", "ORDER", "JUNGLE", "Viego", "Viego"),
                Player("Ally#TEST", "ORDER", "BOTTOM", "Ashe", "Ashe"),
                Player("Enemy1#TEST", "CHAOS", "TOP", "Renekton", "Renekton"),
                Player("Enemy2#TEST", "CHAOS", "JUNGLE", "Khazix", "Kha'Zix"),
                Player("Enemy3#TEST", "CHAOS", "MIDDLE", "MonkeyKing", "Wukong"),
                Player("Enemy4#TEST", "CHAOS", "BOTTOM", "Caitlyn", "Caitlyn"),
                Player("Enemy5#TEST", "CHAOS", "UTILITY", "Nunu", "Nunu y Willump")
            };
            ChampionLineup lineup = ReadLineup(players, "Fran#TEST");
            if (!lineup.IsComplete || lineup.ForRole("top").Id != "Renekton" || lineup.ForRole("adc").Name != "Caitlyn" ||
                lineup.FindRole("Viego") != null || lineup.FindRole("Ashe") != null)
                throw new InvalidOperationException("La alineación incluyó el equipo incorrecto.");
            CheckChampion("15:20 Caitlyn", lineup, "adc", "20:20adc");
            CheckChampion("Caitlyn 15:20", lineup, "adc", "20:20adc");
            CheckChampion("keitlin quince veinte", lineup, "adc", "20:20adc");
            CheckChampion("15:20 Renekton", lineup, "top", "20:20top");
            CheckChampion("renekton quince veinte", lineup, "top", "20:20top");
            CheckChampion("15:20 kha zix", lineup, "jg", "20:20jg");
            CheckChampion("casics tres once", lineup, "jg", "08:11jg", 3, 11);
            CheckChampion("wu kong 15:20", lineup, "mid", "20:20mid");
            CheckChampion("15:20 nunu and willump", lineup, "supp", "20:20supp");

            Equal(ReadLineup(players, "Desconocido").Signature, "");
            var reversed = ReadLineup(players, "Enemy3#TEST");
            Equal(reversed.FindRole("Ashe"), "adc");
            if (reversed.FindRole("Caitlyn") != null) throw new InvalidOperationException("El lado rojo incluyó sus propios campeones.");
            players[3] = Player("Enemy2#TEST", "CHAOS", "NONE", "Khazix", "Kha'Zix");
            players[4] = Player("Enemy3#TEST", "CHAOS", "TOP", "MonkeyKing", "Wukong");
            var unknown = ReadLineup(players, "Fran#TEST");
            if (unknown.IsComplete || unknown.FindRole("Kha'Zix") != null || unknown.FindRole("Renekton") != null)
                throw new InvalidOperationException("Se aceptó una posición desconocida o duplicada.");
            return lineup;
        }

        private static string Player(string id, string team, string position, string raw, string name)
        {
            return "{\"riotId\":\"" + id + "\",\"team\":\"" + team + "\",\"position\":\"" + position +
                "\",\"rawChampionName\":\"game_character_displayname_" + raw + "\",\"championName\":\"" + name + "\"}";
        }

        private static ChampionLineup ReadLineup(string[] players, string name)
        {
            using (var data = new MemoryStream(Encoding.UTF8.GetBytes("[" + string.Join(",", players) + "]")))
                return ChampionLineup.Read(data, name);
        }

        private static void CheckChampion(string phrase, ChampionLineup lineup, string role, string output, int minute = 15, int second = 20)
        {
            Command command;
            if (!VoiceSyntax.TryParse(phrase, lineup, out command)) throw new InvalidOperationException("No se entendió: " + phrase);
            CheckUtterance(command, minute, second, role, "flash");
            var timings = new ActiveTimings();
            timings.Report(command, Cooldowns.Calculate(command, 0, Teleport.Auto, 0), TimeSpan.Zero);
            Equal(timings.Text, output);
        }

        private static void CheckSpoken(string text, int minute, int second, string role, string spell = "flash")
        {
            Command command;
            if (!VoiceSyntax.TryParse(text, out command)) throw new InvalidOperationException("No se entendió: " + text);
            CheckUtterance(command, minute, second, role, spell);
        }

        private static void CheckTyping()
        {
            if (Marshal.SizeOf(typeof(TextTyping.Input)) != 40 ||
                TextTyping.Type(null, "18:22jg", false) != TypingResult.Unavailable)
                throw new InvalidOperationException("La escritura aceptó un destino nulo o el tamaño de INPUT x64 es incorrecto.");

            var timings = new ActiveTimings();
            Track(timings, "13:22 jungla", 0);
            Track(timings, "15:30 mid", 1);
            Track(timings, "16:55 adc", 2);
            string text = timings.TextAt(TimeSpan.FromSeconds(1102));
            Equal(text, "20:30mid, 21:55adc");
            Equal(timings.Text, "18:22jg, 20:30mid, 21:55adc");
            IntPtr layout = GetKeyboardLayout(0);
            string draft = timings.Text + ", 22:03-24:07top teleport";
            foreach (bool capsLock in new[] { false, true })
                Equal(TranslateTyping(draft, layout, capsLock), draft);
        }

        private static string TranslateTyping(string draft, IntPtr layout, bool capsLock)
        {
            var events = new TextTyping.Input[4];
            var keys = new byte[256];
            keys[(int)Keys.CapsLock] = capsLock ? (byte)1 : (byte)0;
            var output = new StringBuilder();
            var letter = new StringBuilder(8);
            foreach (char character in draft)
            {
                int count = TextTyping.Encode(character, layout, capsLock, events);
                for (int i = 0; i < count; i++)
                {
                    var down = events[i];
                    var up = events[count - 1 - i];
                    if (down.Type != 1 || down.Payload.Key.VirtualKey != 0 || down.Payload.Key.Scan != up.Payload.Key.Scan ||
                        ((down.Payload.Key.Flags ^ up.Payload.Key.Flags) != 2))
                        throw new InvalidOperationException("La secuencia dejó una tecla sin soltar.");
                }

                var stroke = events[count / 2 - 1].Payload.Key;
                if (stroke.Flags == 4)
                {
                    output.Append((char)stroke.Scan);
                    continue;
                }
                uint scan = (uint)stroke.Scan | ((stroke.Flags & 1) != 0 ? 0xe000u : 0);
                uint key = MapVirtualKeyEx(scan, 3, layout);
                if (key == 0 || key == (uint)Keys.Enter || key == (uint)Keys.Escape || key == (uint)Keys.Tab)
                    throw new InvalidOperationException("La secuencia incluyó una tecla ajena al texto.");
                keys[(int)Keys.ShiftKey] = count == 4 ? (byte)128 : (byte)0;
                letter.Clear();
                if (ToUnicodeEx(key, scan, keys, letter, letter.Capacity, 4, layout) != 1)
                    throw new InvalidOperationException("Windows no tradujo la pulsación a un carácter.");
                output.Append(letter);
            }
            return output.ToString();
        }

        [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int ToUnicodeEx(uint key, uint scan, byte[] state, StringBuilder text, int capacity, uint flags, IntPtr layout);

        private static void CheckWindow()
        {
            using (var window = new TimerWindow())
            {
                window.CreateControl();
                Control label = null;
                Control selector = null;
                foreach (Control control in window.Controls)
                {
                    if (control is Label && control.Text == "Teleport de top") label = control;
                    if (control is ChoiceField && control.AccessibleName == "Teleport de top") selector = control;
                }
                if (label == null || selector == null || label.Right >= selector.Left ||
                    label.GetPreferredSize(System.Drawing.Size.Empty).Width > label.Width)
                    throw new InvalidOperationException("El rótulo y el selector de Teleport se superponen.");
            }
        }

        private static void CheckPortraitCard(ChampionLineup lineup)
        {
            using (var card = new RoleCard("top") { Size = new Size(85, 96) })
            using (var icon = new Bitmap(32, 32))
            using (var preview = new Bitmap(card.Width, card.Height))
            using (var png = new MemoryStream())
            {
                Color testColor = Color.FromArgb(87, 31, 112);
                using (var graphics = Graphics.FromImage(icon)) graphics.Clear(testColor);
                icon.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                card.SetChampion(lineup.ForRole("top"));
                card.SetPortrait(png.ToArray());
                card.DrawToBitmap(preview, card.ClientRectangle);
                Equal(card.AccessibleName, "top · Renekton");
                if (preview.GetPixel(card.Width / 2, 20).ToArgb() != testColor.ToArgb())
                    throw new InvalidOperationException("El retrato no se dibujó en la tarjeta.");
                card.SetChampion(null);
                card.DrawToBitmap(preview, card.ClientRectangle);
                if (card.AccessibleName != "top" || preview.GetPixel(card.Width / 2, 20).ToArgb() == testColor.ToArgb())
                    throw new InvalidOperationException("Se conservó el retrato de una partida anterior.");
            }
        }

        private static void CheckHotkeys()
        {
            var keys = new[] { Keys.A, Keys.D5, Keys.NumPad5, Keys.LControlKey,
                Keys.F8, Keys.Tab, Keys.Space, Keys.Escape, Keys.Enter };
            foreach (var key in keys)
                if (!HotkeyCapture.IsKeyboardKey(key)) throw new InvalidOperationException("Tecla rechazada: " + key);
            Equal(HotkeyCapture.Display(Keys.D5), "5");
            Equal(HotkeyCapture.Display(Keys.NumPad5), "Num 5");
        }

        private static void CheckUtterance(Command command, int minute, int second, string role, string spell)
        {
            if (command == null || command.Minute != minute || command.Second != second || command.Role != role || command.Spell != spell)
                throw new InvalidOperationException("El dictado emulado no produjo el resultado esperado.");
        }

        private static void Expect(string text, string expected, int haste = 0, Teleport teleport = Teleport.Auto, int level = 0)
        {
            var timings = new ActiveTimings();
            Track(timings, text, 0, haste, teleport, level);
            Equal(timings.Text, expected);
        }

        private static void Track(ActiveTimings timings, string text, double at, int haste = 0, Teleport teleport = Teleport.Auto, int level = 0)
        {
            Command command;
            if (!Command.TryParse(text, out command)) throw new InvalidOperationException("No se entendió " + text);
            timings.Report(command, Cooldowns.Calculate(command, haste, teleport, level), TimeSpan.FromSeconds(at));
        }

        private static void Equal(string actual, string expected)
        {
            if (actual != expected) throw new InvalidOperationException("Se esperaba «" + expected + "» y salió «" + actual + "».");
        }

        private static void Reject(string text)
        {
            Command command;
            if (Command.TryParse(text, out command)) throw new InvalidOperationException("Se aceptó " + text);
        }
    }
}
