using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace FrackSpellTimers
{
    internal static class WhisperGrammar
    {
        internal static string Build(ChampionLineup lineup)
        {
            var roles = Command.Roles.Values.SelectMany(values => values);
            if (lineup != null) roles = roles.Concat(lineup.Aliases).Concat(lineup.Champions.Select(c => c.Name));
            var numbers = Enumerable.Range(0, 100).Select(VoiceSyntax.Cardinal);
            return "comando ::= [ ]? (tiempo sep objetivo | objetivo sep tiempo (sep objetivo)?) (sep hechizo)? [.!?]?\n" +
                "tiempo ::= (\"minuto\" sep)? numero ((sep | [:.,] [ ]?) numero (sep numero)?)?\n" +
                "sep ::= [ ,]+\n" +
                "numero ::= [0-9] [0-9]? | " + Options(numbers) + "\n" +
                "objetivo ::= " + Options(roles) + "\n" +
                "hechizo ::= " + Options(Command.Spells.Values.SelectMany(values => values)) + "\n";
        }

        private static string Options(IEnumerable<string> values)
        {
            var culture = CultureInfo.GetCultureInfo("es");
            return string.Join(" | ", values.Where(s => Regex.IsMatch(s, @"^[\p{L}\p{Nd} '’.-]+$"))
                .SelectMany(s => new[] { s, culture.TextInfo.ToTitleCase(s), s.ToLowerInvariant() })
                .Distinct(StringComparer.Ordinal).Select(s => "\"" + s + "\""));
        }
    }
}
