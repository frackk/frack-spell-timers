using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FrackSpellTimers
{
    internal sealed class Command
    {
        internal readonly int Minute;
        internal readonly int Second;
        internal readonly string Role;
        internal readonly string Spell;

        internal Command(int minute, int second, string role, string spell)
        {
            Minute = minute;
            Second = second;
            Role = role;
            Spell = spell;
        }

        internal int UsedAt { get { return Minute * 60 + Second; } }

        internal static readonly Dictionary<string, string[]> Roles = new Dictionary<string, string[]>
        {
            { "top", new[] { "top", "top lane", "top lein", "superior" } },
            { "jg", new[] { "jungla", "jungle", "jungler", "yungler", "yungla", "yangle", "jg", "jota ge" } },
            { "mid", new[] { "mid", "mit", "mid lane", "mid lein", "medio", "central" } },
            { "adc", new[] { "adc", "a de ce", "a de se", "ad carry", "a de carry", "a de carri", "a de kerri", "de carry", "de carri", "carry", "carri", "kerri", "bot", "bot lane", "tirador" } },
            { "supp", new[] { "support", "soporte", "suport", "sup", "supp", "sub", "sap", "apoyo", "saport" } }
        };

        internal static readonly Dictionary<string, string[]> Spells = new Dictionary<string, string[]>
        {
            { "flash", new[] { "flash", "flas", "destello" } },
            { "tp", new[] { "tp", "te pe", "teleport", "teleportar", "teletransportacion" } },
            { "ignite", new[] { "ignite", "ignait", "ignicion", "prender" } },
            { "barrier", new[] { "barrier", "barrera" } },
            { "heal", new[] { "heal", "curacion", "curar" } },
            { "exhaust", new[] { "exhaust", "extenuacion", "extenuar", "agotamiento" } },
            { "ghost", new[] { "ghost", "fantasma", "espectro" } },
            { "cleanse", new[] { "cleanse", "purificacion", "purificar", "limpiar" } }
        };

        internal static bool TryParse(string text, out Command command)
        {
            return VoiceSyntax.TryParse(text, out command);
        }

        internal static string FindRole(string alias)
        {
            foreach (var role in Roles)
                if (role.Value.Contains(alias)) return role.Key;
            return null;
        }

        internal static string FindSpell(string alias)
        {
            return Spells.FirstOrDefault(spell => spell.Value.Contains(alias)).Key;
        }

        internal static string Normalize(string text)
        {
            string decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            string plain = new string(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
            return Regex.Replace(plain, @"\s+", " ");
        }
    }

    internal enum Teleport { Auto, Picked, TopQuest, TopUpgraded }

    internal struct ReadyTime
    {
        internal readonly int Earliest;
        internal readonly int Latest;

        internal ReadyTime(int earliest, int latest)
        {
            Earliest = earliest;
            Latest = latest;
        }
    }

    internal static class Cooldowns
    {
        private static readonly Dictionary<string, int> BaseSeconds = new Dictionary<string, int>
        {
            { "flash", 300 }, { "ignite", 180 }, { "barrier", 180 },
            { "heal", 240 }, { "exhaust", 240 }, { "ghost", 240 }, { "cleanse", 240 }
        };

        internal static ReadyTime Calculate(Command command, int haste, Teleport teleport, int championLevel)
        {
            int start = command.UsedAt;
            int min;
            int max;
            if (command.Spell == "tp")
            {
                GetTeleportCooldown(command, teleport, championLevel, out min, out max);
            }
            else
            {
                min = max = BaseSeconds[command.Spell];
            }

            min = start + Adjust(min, haste);
            max = start + Adjust(max, haste);
            if (command.Spell == "tp" && start < 600)
                CapAtTeleportUpgrade(command.Role, teleport, championLevel, haste, ref min, ref max);

            return new ReadyTime(min, max);
        }

        private static void GetTeleportCooldown(Command command, Teleport teleport, int level, out int min, out int max)
        {
            if (command.Role != "top") teleport = Teleport.Picked;
            int unleashedMin = UnleashedCooldown(level, 240);
            int unleashedMax = UnleashedCooldown(level, 330);
            int pickedMin = command.Minute < 10 ? 300 : unleashedMin;
            int pickedMax = command.Minute < 10 ? 300 : unleashedMax;

            switch (teleport)
            {
                case Teleport.TopQuest:
                    min = max = 390;
                    break;
                case Teleport.TopUpgraded:
                    min = command.Minute < 10 ? 300 : unleashedMin - 30;
                    max = command.Minute < 10 ? 300 : unleashedMax - 30;
                    break;
                case Teleport.Picked:
                    min = pickedMin;
                    max = pickedMax;
                    break;
                default:
                    min = Math.Min(pickedMin, command.Minute < 10 ? 300 : unleashedMin - 30);
                    max = 390;
                    break;
            }
        }

        private static void CapAtTeleportUpgrade(string role, Teleport teleport, int level, int haste, ref int min, ref int max)
        {
            if (role != "top") teleport = Teleport.Picked;
            if (teleport == Teleport.TopQuest) return;
            int reduction = teleport == Teleport.Picked ? 0 : 30;
            min = Math.Min(min, 600 + Adjust(UnleashedCooldown(level, 240) - reduction, haste));
            if (teleport != Teleport.Auto)
                max = Math.Min(max, 600 + Adjust(UnleashedCooldown(level, 330) - reduction, haste));
        }

        private static int UnleashedCooldown(int level, int unknownLevelCooldown)
        {
            return level == 0 ? unknownLevelCooldown : 330 - 10 * (Math.Min(level, 10) - 1);
        }

        private static int Adjust(int baseSeconds, int haste)
        {
            return (int)Math.Round(baseSeconds * 100.0 / (100 + haste), MidpointRounding.AwayFromZero);
        }
    }
}
