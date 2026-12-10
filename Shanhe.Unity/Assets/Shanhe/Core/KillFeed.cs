using System;
using System.Collections.Generic;

namespace Shanhe.Core
{
    public sealed class KillFeedEntry
    {
        public string Attacker { get; }
        public string Victim { get; }
        public bool AttackerFriendly { get; }
        public bool VictimFriendly { get; }
        public bool Explosive { get; }
        public double OccurredAt { get; }

        internal KillFeedEntry(string attacker, string victim, bool attackerFriendly,
            bool victimFriendly, bool explosive, double occurredAt)
        {
            Attacker = attacker;
            Victim = victim;
            AttackerFriendly = attackerFriendly;
            VictimFriendly = victimFriendly;
            Explosive = explosive;
            OccurredAt = occurredAt;
        }
    }

    public sealed class KillFeed
    {
        public const int Capacity = 4;
        public const double LifetimeSeconds = 5;
        private readonly List<KillFeedEntry> entries = new List<KillFeedEntry>(Capacity);
        private double elapsed;
        public IReadOnlyList<KillFeedEntry> Entries { get; }

        public KillFeed() => Entries = entries.AsReadOnly();

        public void Record(string attacker, string victim, bool attackerFriendly, double now,
            bool? victimFriendly = null, bool explosive = false)
        {
            if (string.IsNullOrWhiteSpace(attacker)) throw new ArgumentException("Attacker needs a name.", nameof(attacker));
            if (string.IsNullOrWhiteSpace(victim)) throw new ArgumentException("Victim needs a name.", nameof(victim));
            Advance(now);
            if (entries.Count == Capacity) entries.RemoveAt(0);
            entries.Add(new KillFeedEntry(attacker, victim, attackerFriendly,
                victimFriendly ?? !attackerFriendly, explosive, now));
        }

        public void Advance(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now) || now < elapsed)
                throw new ArgumentOutOfRangeException(nameof(now), "Feed time must be finite and cannot move backward.");
            elapsed = now;
            while (entries.Count > 0 && now - entries[0].OccurredAt >= LifetimeSeconds)
                entries.RemoveAt(0);
        }

        public void Clear()
        {
            entries.Clear();
            elapsed = 0;
        }
    }
}
