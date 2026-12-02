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
        internal static readonly string[] Separators = { "con", "y", "minuto", "minutos", "dos puntos" };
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
            return forms.ToArray();
        }

        internal static bool TryParse(string input, out Command command)
        {
            command = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string text = Command.Normalize(input.Trim().TrimEnd('.', ',', '!', '?'));
            text = Regex.Replace(text, @"^minutos?\s+", "");
            if (Command.TryParse(text, out command)) return true;

            var packed = Regex.Match(text, @"^([0-9]{1,2})([0-5][0-9])\s+(.+)$");
            if (packed.Success && Command.TryParse(packed.Groups[1].Value + ":" + packed.Groups[2].Value + " " + packed.Groups[3].Value, out command))
                return true;

            var words = Regex.Replace(text, @"\s*:\s*", " con ").Split(' ');
            for (int startRole = 1; startRole < words.Length; startRole++)
            {
                Command role;
                if (!Command.TryParse("0 " + string.Join(" ", words, startRole, words.Length - startRole), out role)) continue;
                int minute, second;
                if (!TryTime(string.Join(" ", words, 0, startRole), out minute, out second)) continue;
                command = new Command(minute, second, role.Role, role.Spell);
                return true;
            }
            return false;
        }

        private static bool TryTime(string text, out int minute, out int second)
        {
            text = Regex.Replace(text, @"\s+segundos?$", "");
            second = 0;
            if (TryNumber(Regex.Replace(text, @"\s+minutos?$", ""), 100, false, out minute)) return true;

            string[] parts = text.Split(' ');
            for (int split = parts.Length - 1; split > 0; split--)
            {
                string first = string.Join(" ", parts, 0, split);
                string last = string.Join(" ", parts, split, parts.Length - split);
                if (!TryNumber(first, 100, true, out minute)) continue;
                foreach (string separator in Separators)
                    if (last.StartsWith(separator + " ", StringComparison.Ordinal))
                    {
                        last = last.Substring(separator.Length + 1);
                        break;
                    }
                if (TryNumber(last, 60, true, out second)) return true;
            }
            return false;
        }

        private static bool TryNumber(string text, int limit, bool allowPair, out int number)
        {
            if (Cardinals.TryGetValue(text == "un" ? "uno" : text, out number) ||
                int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number)) return number < limit;
            if (!allowPair) return false;

            string[] digits = text.Split(' ');
            int first, last;
            if (digits.Length != 2 || !TryNumber(digits[0], 10, false, out first) || !TryNumber(digits[1], 10, false, out last)) return false;
            number = 10 * first + last;
            return number < limit;
        }

        private static string Cardinal(int value)
        {
            if (value < Small.Length) return Small[value];
            string tens = Tens[value / 10 - 3];
            return value % 10 == 0 ? tens : tens + " y " + Small[value % 10];
        }
    }
}
