using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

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
                    Reject("12:53 jungla smite");
                    Reject("12:53 jungla flash extra");
                    log.WriteLine("OK: 26 casos de entradas y cooldowns.");

                    CheckActiveTimings();
                    log.WriteLine("OK: acumulación, vencimientos individuales, reemplazos y reinicio de lista.");

                    using (var window = new TimerWindow()) { window.CreateControl(); }
                    log.WriteLine("OK: ventana de Windows inicializada.");

                    var clock = Stopwatch.StartNew();
                    Voice.CreateGrammar(CultureInfo.GetCultureInfo("es-ES"));
                    log.WriteLine("OK: gramática de voz compilada en {0} ms.", clock.ElapsedMilliseconds);

                    try
                    {
                        using (var engine = new Voice()) { }
                        log.WriteLine("OK: reconocedor local de español cargado.");
                    }
                    catch (InvalidOperationException error) { log.WriteLine("Voz pendiente en este entorno: " + error.Message); }
                    return 0;
                }
                catch (Exception error)
                {
                    log.WriteLine(error);
                    return 1;
                }
            }
        }

        private static void CheckActiveTimings()
        {
            var timings = new ActiveTimings();
            Track(timings, "13:22 jungla", 0);
            Track(timings, "15:27 support", 125);
            Track(timings, "15:29 AD carry", 127);
            Equal(timings.Text, "18:22jg, 20:27supp, 20:29adc");
            timings.Expire(TimeSpan.FromSeconds(299.999));
            Equal(timings.Text, "18:22jg, 20:27supp, 20:29adc");
            timings.Expire(TimeSpan.FromSeconds(300));
            Equal(timings.Text, "20:27supp, 20:29adc");
            timings.Expire(TimeSpan.FromSeconds(425));
            Equal(timings.Text, "20:29adc");
            timings.Expire(TimeSpan.FromSeconds(427));
            Equal(timings.Text, "");

            Track(timings, "25:12 top tp", 450);
            Track(timings, "25:16 top", 454);
            Track(timings, "25:18 top destello", 456);
            Track(timings, "25:17 top destello", 455);
            Equal(timings.Text, "28:42-31:42top tp, 30:18top");
            timings.Expire(TimeSpan.FromSeconds(755));
            Equal(timings.Text, "28:42-31:42top tp, 30:18top");
            timings.Expire(TimeSpan.FromSeconds(756));
            Equal(timings.Text, "28:42-31:42top tp");
            timings.Expire(TimeSpan.FromSeconds(840));
            Equal(timings.Text, "");

            Track(timings, "08:00 top barrera", 880);
            timings.Clear();
            Equal(timings.Text, "");
            if (timings.Count != 0) throw new InvalidOperationException("La lista no se reinició.");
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
