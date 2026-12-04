using System;
using System.Collections.Generic;
using System.Linq;

namespace FrackSpellTimers
{
    internal sealed class VoiceChoices
    {
        private sealed class Candidate
        {
            internal Command Command;
            internal float Grammar;
            internal float Dictation;
            internal float Score
            {
                get { return Math.Max(Grammar, Dictation) + (Grammar > 0 && Dictation > 0 ? 0.12f : 0); }
            }
        }

        private readonly List<Candidate> candidates = new List<Candidate>();
        private readonly TimeSpan? gameTime;
        internal int Count { get { return candidates.Count; } }

        internal VoiceChoices(TimeSpan? gameTime) { this.gameTime = gameTime; }

        internal void Add(Command command, float confidence, bool freeDictation)
        {
            var match = candidates.Find(item => item.Command.UsedAt == command.UsedAt &&
                item.Command.Role == command.Role && item.Command.Spell == command.Spell);
            if (match == null)
            {
                match = new Candidate { Command = command };
                candidates.Add(match);
            }
            if (freeDictation) match.Dictation = Math.Max(match.Dictation, confidence);
            else match.Grammar = Math.Max(match.Grammar, confidence);
        }

        internal Command Resolve()
        {
            var ranked = candidates.OrderByDescending(Rank).ToArray();
            if (ranked.Length == 0) return null;
            var best = ranked[0];
            float minimum = best.Grammar > 0 ? 0.47f : 0.58f;
            if (best.Score < minimum || (ranked.Length > 1 && Rank(best) - Rank(ranked[1]) < 0.05f)) return null;
            return best.Command;
        }

        private float Rank(Candidate candidate)
        {
            bool future = gameTime.HasValue && candidate.Command.UsedAt > gameTime.Value.TotalSeconds + 3;
            return candidate.Score - (future ? 0.09f : 0);
        }
    }
}
