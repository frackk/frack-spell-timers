using System;
using System.Collections.Generic;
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
            else if (entries[index].UsedAt < timing.UsedAt ||
                (entries[index].UsedAt == timing.UsedAt && entries[index].ReportedAt <= reportedAt)) entries[index] = timing;
        }

        internal bool Expire(TimeSpan now) { return entries.RemoveAll(entry => entry.ExpiresAt <= now) > 0; }

        internal void Clear() { entries.Clear(); }

        internal string Text { get { return TextAt(null); } }

        internal string TextAt(TimeSpan? now)
        {
            return string.Join(", ", entries.Where(entry => !now.HasValue || entry.ExpiresAt > now.Value).Select(entry => entry.Text));
        }

        internal string Countdown(string role, TimeSpan? now, out string spell)
        {
            Timing next = null;
            foreach (Timing entry in entries)
                if (entry.Role == role && (!now.HasValue || entry.ExpiresAt > now.Value) && (next == null || entry.ExpiresAt < next.ExpiresAt))
                    next = entry;

            spell = next == null ? "" : next.Spell;
            if (next == null) return "—";
            if (!now.HasValue) return "?";
            return MatchClock.Format((int)Math.Ceiling((next.ExpiresAt - now.Value).TotalSeconds));
        }

        private sealed class Timing
        {
            internal readonly string Role;
            internal readonly string Spell;
            internal readonly int UsedAt;
            internal readonly TimeSpan ReportedAt;
            internal readonly TimeSpan ExpiresAt;
            internal readonly string Text;

            internal Timing(Command command, ReadyTime ready, TimeSpan reportedAt)
            {
                Role = command.Role;
                Spell = command.Spell;
                UsedAt = command.UsedAt;
                ReportedAt = reportedAt;
                ExpiresAt = TimeSpan.FromSeconds(ready.Latest);

                string when = MatchClock.Format(ready.Earliest);
                if (ready.Earliest != ready.Latest) when += "-" + MatchClock.Format(ready.Latest);
                Text = when + Role + (Spell == "flash" ? "" : " " + Spell);
            }

        }
    }
}
