using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace FrackSpellTimers
{
    internal static class VoiceSyntax
    {
        private static readonly string[] Small =
        {
            "cero", "uno", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez",
            "once", "doce", "trece", "catorce", "quince", "dieciséis", "diecisiete", "dieciocho", "diecinueve",
            "veinte", "veintiuno", "veintidós", "veintitrés", "veinticuatro", "veinticinco", "veintiséis",
            "veintisiete", "veintiocho", "veintinueve"
        };
        private static readonly string[] Tens = { "treinta", "cuarenta", "cincuenta", "sesenta", "setenta", "ochenta", "noventa" };
        internal static readonly string[] Separators = { "minuto con", "minutos con", "minuto y", "minutos y", "con", "y", "minuto", "minutos", "dos puntos", "segundo", "segundos" };
        internal static readonly string[] Prefixes = { "minuto", "minutos", "al minuto" };
        private static readonly Dictionary<string, int> Cardinals = Enumerable.Range(0, 100).ToDictionary(n => Command.Normalize(Cardinal(n)));

        internal static string[] NumberForms(int limit)
        {
            var forms = new List<string>();
            for (int i = 0; i < limit; i++)
            {
                forms.Add(Cardinal(i));
                forms.Add(Small[i / 10] + " " + Small[i % 10]);
            }
            forms.Add("un");
            forms.Add("una");
            for (int i = 21; i < limit; i += 10)
                forms.Add(i == 21 ? "veintiún" : Tens[i / 10 - 3] + " y un");
            return forms.ToArray();
        }

        internal static bool TryParse(string input, out Command command)
        {
            return TryParse(input, null, out command);
        }

        internal static bool TryParse(string input, ChampionLineup lineup, out Command command)
        {
            command = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string text = Command.Normalize(Regex.Replace(input, @"(?<!\d)[.,]|[.,](?!\d)|[;!?¡¿…«»“”""]", " "));
            if (TryOrder(text, lineup, true, out command)) return true;
            for (int split = text.LastIndexOf(' '); split > 0; split = text.LastIndexOf(' ', split - 1))
            {
                string spell = Command.FindSpell(text.Substring(split + 1));
                if (spell == null || !TryOrder(text.Substring(0, split), lineup, false, out command)) continue;
                command = new Command(command.Minute, command.Second, command.Role, spell);
                return true;
            }
            command = null;
            return false;
        }

        private static bool TryOrder(string text, ChampionLineup lineup, bool allowAttachedSpell, out Command command)
        {
            for (int split = text.IndexOf(' '); split >= 0; split = text.IndexOf(' ', split + 1))
            {
                string first = text.Substring(0, split);
                string last = text.Substring(split + 1);
                if (TryParts(first, last, lineup, allowAttachedSpell, out command) ||
                    TryParts(last, first, lineup, allowAttachedSpell, out command)) return true;
            }
            // Al repetir el objetivo, ambos extremos deben identificar el mismo rol.
            for (int left = text.IndexOf(' '); left > 0; left = text.IndexOf(' ', left + 1))
            {
                string role = FindRole(text.Substring(0, left), lineup);
                if (role == null) continue;
                for (int right = text.LastIndexOf(' '); right > left; right = text.LastIndexOf(' ', right - 1))
                {
                    int minute, second;
                    if (FindRole(text.Substring(right + 1), lineup) == role &&
                        TryTime(text.Substring(left + 1, right - left - 1), out minute, out second))
                    {
                        command = new Command(minute, second, role, "flash");
                        return true;
                    }
                }
            }
            command = null;
            return false;
        }

        private static bool TryParts(string time, string target, ChampionLineup lineup, bool allowAttachedSpell, out Command command)
        {
            command = null;
            string role = FindRole(target, lineup);
            string spell = "flash";
            if (role == null && allowAttachedSpell)
            {
                for (int split = target.LastIndexOf(' '); split > 0; split = target.LastIndexOf(' ', split - 1))
                {
                    spell = Command.FindSpell(target.Substring(split + 1));
                    if (spell != null && (role = FindRole(target.Substring(0, split), lineup)) != null) break;
                }
            }
            int minute, second;
            if (role == null || !TryTime(time, out minute, out second)) return false;
            command = new Command(minute, second, role, spell);
            return true;
        }

        private static string FindRole(string target, ChampionLineup lineup)
        {
            return Command.FindRole(target) ?? (lineup == null ? null : lineup.FindRole(target));
        }

        private static bool TryTime(string text, out int minute, out int second)
        {
            // Spanish dictation can write the number phonetically, especially before "sup".
            // Apply these spellings only to the time after resolving the role or champion.
            text = Regex.Replace(text, @"\b(?:dias|dies)\b", "diez");
            text = Regex.Replace(text, @"(?<=\d)(?=[a-z])|(?<=[a-z])(?=\d)", " ");
            text = Regex.Replace(text, @"^(?:al )?minutos?\s+", "");
            text = Regex.Replace(text, @"\s+segundos?$", "");
            second = 0;
            if (TryNumber(Regex.Replace(text, @"\s+minutos?$", ""), 100, false, out minute)) return true;

            var packed = Regex.Match(text, @"^([0-9]{1,2})\s*[:.,]\s*([0-5]?[0-9])$");
            if (!packed.Success) packed = Regex.Match(text, @"^([0-9]{1,2})([0-5][0-9])$");
            if (packed.Success)
            {
                minute = int.Parse(packed.Groups[1].Value, CultureInfo.InvariantCulture);
                second = int.Parse(packed.Groups[2].Value, CultureInfo.InvariantCulture);
                return true;
            }
            text = Regex.Replace(text, @"\s*:\s*", " dos puntos ");

            string[] parts = text.Split(' ');
            for (int split = parts.Length - 1; split > 0; split--)
                if (TrySplit(parts, split, false, out minute, out second)) return true;
            for (int split = parts.Length - 1; split > 0; split--)
                if (TrySplit(parts, split, true, out minute, out second)) return true;
            if (parts.Length == 1 && text.Length >= 5)
            {
                for (int cut = 2; cut < text.Length - 1; cut++)
                {
                    int first, last;
                    if (Cardinals.TryGetValue(text.Substring(0, cut), out first) &&
                        Cardinals.TryGetValue(text.Substring(cut), out last) && last < 60)
                    {
                        minute = first;
                        second = last;
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool TrySplit(string[] parts, int split, bool allowPair, out int minute, out int second)
        {
            second = 0;
            string first = string.Join(" ", parts, 0, split);
            if (!TryNumber(first, 100, allowPair, out minute)) return false;
            string last = string.Join(" ", parts, split, parts.Length - split);
            foreach (string separator in Separators)
            {
                if (!last.StartsWith(separator + " ", StringComparison.Ordinal)) continue;
                last = last.Substring(separator.Length + 1);
                break;
            }
            return TryNumber(last, 60, true, out second);
        }

        private static bool TryNumber(string text, int limit, bool allowPair, out int number)
        {
            if (text == "una") text = "uno";
            if (text.EndsWith("un", StringComparison.Ordinal)) text += "o";
            if (Cardinals.TryGetValue(text, out number) ||
                (text.Length <= 2 && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number)))
                return number < limit;

            number = 0;
            if (!allowPair) return false;

            string[] digits = text.Split(' ');
            int first, last;
            if (digits.Length != 2 || !TryNumber(digits[0], 10, false, out first) || !TryNumber(digits[1], 10, false, out last)) return false;
            number = 10 * first + last;
            return number < limit;
        }

        internal static string Cardinal(int value)
        {
            if (value < Small.Length) return Small[value];
            string tens = Tens[value / 10 - 3];
            return value % 10 == 0 ? tens : tens + " y " + Small[value % 10];
        }
    }
}
