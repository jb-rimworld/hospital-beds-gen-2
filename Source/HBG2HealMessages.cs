using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // How the bed announces cured scars. Stored as the number: never renumber.
    public enum HBG2HealMessageMode { Never = 0, OneHourApart = 1, Always = 2 }

    // Message throttle for the scar cure. Never: silence. Always: one message per cured condition (the old behaviour). OneHourApart:
    // cures are collected per pawn and announced as one line ("Healed on Bob: cut x3, scar") at most once per in-game hour; what
    // arrives inside the hour waits; everything goes out with the first scan once the hour since the last message is over. Nothing here is saved: after a load the
    // counters start empty.
    internal static class HBG2HealMessages
    {
        internal const int HourTicks = 2500;

        sealed class Pending
        {
            public Pawn pawn;
            public int lastSent = int.MinValue / 2;
            public readonly List<string> labels = new List<string>();
            public readonly List<int> counts = new List<int>();
            public bool Any => labels.Count > 0;
            public void Add(string label)
            {
                int i = labels.IndexOf(label);
                if (i >= 0) counts[i]++; else { labels.Add(label); counts.Add(1); }
            }
        }

        static readonly Dictionary<int, Pending> byPawn = new Dictionary<int, Pending>();
        static readonly List<int> scratch = new List<int>();

        // Messages sent since the game started (tests count these; Message() itself keeps no public list).
        internal static int Sent;
        internal static string LastText;

        internal static HBG2HealMessageMode Mode
        {
            get { var k = HBG2Features.K; return k == null ? HBG2HealMessageMode.OneHourApart : k.GetEnum<HBG2HealMessageMode>(HBG2Settings.HealMessages); }
        }

        internal static void Reset() { byPawn.Clear(); }

        static int Now => Find.TickManager?.TicksGame ?? 0;

        // A condition of this pawn was cured by the bed.
        internal static void Healed(Pawn pawn, Hediff hediff) => Healed(pawn, hediff?.def?.label ?? "?", hediff?.Label, Now);

        internal static void Healed(Pawn pawn, string groupLabel, string singleLabel, int now)
        {
            var mode = Mode;
            if (mode == HBG2HealMessageMode.Never || pawn == null || !PawnUtility.ShouldSendNotificationAbout(pawn)) return;
            if (mode == HBG2HealMessageMode.Always)
            {
                Send("MessagePermanentWoundHealed".Translate("Hospital Beds Gen 2", pawn.LabelShort, singleLabel ?? groupLabel, pawn.Named("PAWN")), pawn);
                return;
            }
            if (!byPawn.TryGetValue(pawn.thingIDNumber, out var p)) byPawn[pawn.thingIDNumber] = p = new Pending { pawn = pawn };
            p.Add(groupLabel);   // goes out with the next scan (FlushDue), so a burst lands in one line
        }

        // Called from every scan: sends what waited for its hour. Cheap (one entry per pawn that was healed lately).
        internal static void FlushDue() => FlushDue(Now);

        internal static void FlushDue(int now)
        {
            if (byPawn.Count == 0) return;
            scratch.Clear();
            foreach (var kv in byPawn)
            {
                var p = kv.Value;
                if (p.pawn == null || p.pawn.Destroyed || p.pawn.Dead) scratch.Add(kv.Key);
                else if (p.Any && now - p.lastSent >= HourTicks && Mode == HBG2HealMessageMode.OneHourApart) Flush(p, now);
                else if (!p.Any && now - p.lastSent >= HourTicks * 4) scratch.Add(kv.Key);
            }
            for (int i = 0; i < scratch.Count; i++) byPawn.Remove(scratch[i]);
        }

        static void Flush(Pending p, int now)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < p.labels.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(p.counts[i] > 1 ? (string)"HBG2.HealMsg.Item".Translate(p.labels[i], p.counts[i]) : p.labels[i]);
            }
            p.labels.Clear(); p.counts.Clear();
            p.lastSent = now;
            Send("HBG2.HealMsg.Summary".Translate(p.pawn.LabelShort, sb.ToString(), p.pawn.Named("PAWN")), p.pawn);
        }

        static void Send(TaggedString text, Pawn pawn)
        {
            Sent++; LastText = text;
            Messages.Message(text, pawn, MessageTypeDefOf.PositiveEvent);
        }
    }
}
