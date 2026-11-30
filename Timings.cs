using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FrackSpellTimers
{
    internal sealed class ActiveTimings
    {
        private readonly List<Timing> entries = new List<Timing>();

        internal int Count { get { return entries.Count; } }

        internal void Report(Command command, ReadyTime ready, TimeSpan reportedAt)
        {
            int index = entries.FindIndex(entry => entry.Role == command.Role && entry.Spell == command.Spell);
            var timing = new Timing(command, ready, reportedAt);
            if (index < 0) entries.Add(timing);
            else if (entries[index].ReportedAt <= reportedAt) entries[index] = timing;
        }

        internal bool Expire(TimeSpan now) { return entries.RemoveAll(entry => entry.ExpiresAt <= now) > 0; }

        internal void Clear() { entries.Clear(); }

        internal string Text { get { return string.Join(", ", entries.Select(entry => entry.Text)); } }

        internal string Countdown(string role, TimeSpan now, out string spell)
        {
            Timing next = null;
            foreach (Timing entry in entries)
                if (entry.Role == role && entry.ExpiresAt > now && (next == null || entry.ExpiresAt < next.ExpiresAt))
                    next = entry;

            spell = next == null ? "" : next.Spell;
            return next == null ? "—" : FormatTime((int)Math.Ceiling((next.ExpiresAt - now).TotalSeconds));
        }

        private static string FormatTime(int seconds)
        {
            return (seconds / 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        private sealed class Timing
        {
            internal readonly string Role;
            internal readonly string Spell;
            internal readonly TimeSpan ReportedAt;
            internal readonly TimeSpan ExpiresAt;
            internal readonly string Text;

            internal Timing(Command command, ReadyTime ready, TimeSpan reportedAt)
            {
                Role = command.Role;
                Spell = command.Spell;
                ReportedAt = reportedAt;
                ExpiresAt = reportedAt + TimeSpan.FromSeconds(ready.Latest - command.UsedAt);

                string when = FormatTime(ready.Earliest);
                if (ready.Earliest != ready.Latest) when += "-" + FormatTime(ready.Latest);
                Text = when + Role + (Spell == "flash" ? "" : " " + Spell);
            }

        }
    }
}
