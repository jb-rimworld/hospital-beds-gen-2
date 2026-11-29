using System.Collections.Generic;
using System.Linq;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace HospitalBedsGen2
{
    // Per-map throttled scan that handles the two healing aspects that cannot be done via stats/Heal:
    //   1. Wound-infection clearing (severity pushed down, scaled by the bed's infection factor).
    //   2. The optional "Luciferium Edition" cure of permanent injuries / scars / chronic diseases,
    //      and (cheat bed only) missing-limb regrowth + clinical-death unlock.
    // Driven by HBG2Mod.OnTick (the framework's game component), not by a MapComponent of our own: a save names no class of this mod.
    // The only state is a transient per-pawn countdown per map; the framework's MapData reset forgets a map's countdowns when the map is
    // created, loaded or removed (HBG2Mod.Register).
    internal static class HBG2HealScan
    {
        private const int ScanInterval = 200;                  // ticks between scans of one map
        private const float InfectionBasePerDay = 0.7f;        // base infection recovery rate, scaled by factor
        private const float TicksPerDayF = 60000f;
        private const int LuciBaseInterval = 5000;             // ticks per permanent-heal event at factor 1 (~2h)
        private const float MeanHeal = 0.04f / 6f;             // LHM per-event severity fraction (~0.0067)
        private const float HealDev = MeanHeal / 2f;           // speed comes from the interval, not the bite
        private const float SeriousCurePerDay = 6f;            // base severity drained/day from serious conditions
                                                               // (×factor; overpowers stroke's +2/day ramp etc.)
        private const float ParasiteMeanTicks = 20000f;        // mean time to cure gut worms / muscle parasites at bed factor 1 (~8 h)
        private static readonly List<Hediff> condBuffer = new List<Hediff>();   // reused: no allocation per scan

        // Transient per-pawn countdown for the permanent-heal cadence (never saved; re-primes after a load), per Map object.
        private static readonly Dictionary<Map, Dictionary<Pawn, int>> countdowns = new Dictionary<Map, Dictionary<Pawn, int>>();
        private static readonly List<Pawn> pruneBuffer = new List<Pawn>();
        private static Dictionary<Pawn, int> CountdownsOf(Map map)
        {
            if (!countdowns.TryGetValue(map, out var d)) countdowns[map] = d = new Dictionary<Pawn, int>();
            return d;
        }

        // MapData reset: a map was created, is about to be loaded, or was removed.
        internal static void ForgetMap(Map map) { if (map != null) countdowns.Remove(map); }

        // A new Game object (SaveData reset): nothing of the last game may survive.
        internal static void ResetAll() { countdowns.Clear(); pruneBuffer.Clear(); }

        // Countdowns held right now (tests: the reset really forgets).
        internal static int CountdownMaps => countdowns.Count;

        // Scans that passed the "map has Gen 2 beds" early-out (diagnosis and the perf test).
        public static int ScansWithBeds;

        // Every tick from HBG2Mod.OnTick: each map is scanned every 200 ticks, staggered by the map's hash like a MapComponent tick.
        internal static void Tick()
        {
            var maps = Find.Maps;
            if (maps == null) return;
            for (int i = 0; i < maps.Count; i++)
            {
                var map = maps[i];
                if (map != null && map.IsHashIntervalTick(ScanInterval)) Scan(map);
            }
        }

        // One scan of a map (tests call it directly). The pawn loop runs inside the framework's error fence: an exception (another mod's
        // hediff, a broken pawn) is logged once, the game goes on, and three in a row pause Healing with a letter that says so.
        internal static void Scan(Map map)
        {
            // Healing switched off: Gen 2 beds heal like vanilla hospital beds, the scan has nothing to do.
            if (!HBG2Features.HealingOn) { ForgetMap(map); return; }

            // Periodically drop stale countdown entries for pawns that left / died.
            // (2400 is a multiple of ScanInterval so the nested hash-interval actually fires.)
            if (countdowns.TryGetValue(map, out var cds) && cds.Count > 0 && map.IsHashIntervalTick(2400))
            {
                pruneBuffer.Clear();
                foreach (var kv in cds)
                {
                    Pawn p = kv.Key;
                    if (p == null || p.Dead || !p.Spawned || p.Map != map) pruneBuffer.Add(p);
                }
                for (int i = 0; i < pruneBuffer.Count; i++) cds.Remove(pruneBuffer[i]);
            }

            // Early-out: a map without any Gen 2 bed costs one dictionary lookup per bed def every 200 ticks.
            if (!HBG2Core.MapHasGen2Bed(map)) { ForgetMap(map); return; }
            ScansWithBeds++;

            var k = HBG2Features.K;
            if (k != null) k.Run(HBG2Settings.Healing, "heal scan", () => ScanPawns(map));   // one small delegate per scan of a map with beds
            else ScanPawns(map);
        }

#if JB_TESTS
        internal static bool testThrowOnce;   // hbg2.fence: proves the fence
#endif

        private static void ScanPawns(Map map)
        {
#if JB_TESTS
            if (testThrowOnce) { testThrowOnce = false; throw new System.InvalidOperationException("[JBTEST-EXPECTED] heal scan fence test"); }
#endif
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn == null || pawn.Dead || pawn.health == null) continue;

                Building_Bed bed = HBG2Core.Gen2BedOf(pawn);
                if (bed == null) continue;

                HandleInfections(pawn, bed);

                bool cheatBed = HBG2Core.IsCheatBed(bed) && HBG2Features.MiracleWorks;
                bool luciOn = cheatBed || HBG2Features.IsOn(HBG2Area.PermanentCure);
                // Parasites, illnesses, emergencies and modded conditions: through the framework's shared classifier. Deliberately NOT
                // deferred to Luciferium (the scar rule below only covers scars and chronic diseases; the drug cured none of these).
                HandleConditions(pawn, bed, luciOn);
                if (luciOn)
                {
                    HandlePermanent(map, pawn, bed, cheatBed);
                }
            }
        }

        private static void HandleInfections(Pawn pawn, Building_Bed bed)
        {
            float factor = HBG2Core.InfectionFactor(bed);
            if (factor <= 1f) return;

            float drop = factor * InfectionBasePerDay * (ScanInterval / TicksPerDayF);

            List<Hediff> toRemove = null;
            var hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (!HBG2Core.IsImmunizable(h)) continue;
                if (!HBG2Core.IsWoundInfection(h)) continue; // diseases stay moderate (handled by the immunity stat)

                h.Severity -= drop;
                if (h.Severity <= 0.001f)
                {
                    (toRemove ?? (toRemove = new List<Hediff>())).Add(h);
                }
            }

            if (toRemove != null)
            {
                foreach (var h in toRemove) pawn.health.RemoveHediff(h);
            }
        }

        // Everything the classifier calls curable beyond scars and chronic diseases (those keep their own cadence in HandlePermanent):
        //   * Parasite (gut worms, muscle parasites): severity never moves, so a stateless chance per scan removes them (mean ~8 h / factor).
        //   * Disease, Acute, Temporary and (setting) modded conditions, Luciferium edition and miracle bed only: severity drained, then cured.
        // Anesthesia, addictions, tolerance, implants, pregnancy, life support and undiagnosed conditions never reach this (Kind None/Excluded).
        private static void HandleConditions(Pawn pawn, Building_Bed bed, bool luciOn)
        {
            // a tier that is switched off (healing off, miracle bed without Cheats) heals like a vanilla bed: nothing extra, no parasites either
            if (!HBG2Features.TierActive(HBG2Core.IndexOf(bed.def))) return;
            KitHealMask mask = KitHealMask.None;
            if (HBG2Features.Bool(HBG2Settings.CureParasites)) mask |= KitHealMask.Parasite;
            if (luciOn && HBG2Features.Bool(HBG2Settings.CureDiseases))
            {
                mask |= KitHealMask.Disease | KitHealMask.Acute | KitHealMask.Temporary;
                if (HBG2Features.Bool(HBG2Settings.CureModded)) mask |= KitHealMask.Modded;
            }
            if (mask == KitHealMask.None) return;

            float factor = HBG2Core.WoundFactor(bed);
            if (factor <= 0f) return;
            float drop = factor * SeriousCurePerDay * (ScanInterval / TicksPerDayF);
            float chance = KitHealth.Chance(ScanInterval, ParasiteMeanTicks / factor);

            condBuffer.Clear();
            var hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h?.def == null) continue;
                KitHealKind kind = KitHealth.Kind(h);
                if (kind == KitHealKind.None || kind == KitHealKind.Excluded || kind == KitHealKind.Derived) continue;   // Derived: its cause is cured instead
                if (HBG2Core.SeriousCurableDefs.Contains(h.def)) continue;                                                // DriveDownSerious has it
                if (!KitHealth.IsCurable(h, mask)) continue;

                if (kind == KitHealKind.Parasite)
                {
                    if (Rand.Value < chance) condBuffer.Add(h);
                }
                else if (kind == KitHealKind.Disease || kind == KitHealKind.Acute || kind == KitHealKind.Temporary)
                {
                    h.Severity -= drop;
                    if (h.Severity <= Mathf.Max(0.02f, h.def.minSeverity + 0.001f)) condBuffer.Add(h);
                }
            }
            for (int i = 0; i < condBuffer.Count; i++) KitHealth.Cure(condBuffer[i]);
            condBuffer.Clear();
        }

        private static void HandlePermanent(Map map, Pawn pawn, Building_Bed bed, bool cheatBed)
        {
            float factor = Mathf.Max(1f, HBG2Core.WoundFactor(bed));

            // (A) Strong, reliable cure of serious lasting conditions (surgery-removable + brain damage +
            //     vanilla heart attack). Runs every scan so it overpowers self-worsening (stroke +2/day, etc.).
            DriveDownSerious(pawn, factor);

            // (B) Cheat bed only: restore vital organs (clears MIFB organ-failure + heart locks), clear the
            //     cardiac/clinical-death lock hediffs, and regrow the biggest missing part.
            if (cheatBed) HandleCheatExtras(pawn);

            // (C) Slow Luciferium-style random pick of one permanent injury / scar / chronic disease.
            //     Cooperation: if the pawn is already on Luciferium / Luci Heals More / Luciferium Overhaul,
            //     leave the scar/chronic curing to that system (no double-heal). The serious-condition drain in
            //     (A) still runs — those systems don't cure fractures/stroke/paralysis. The cheat bed ignores
            //     cooperation (it is meant to out-heal everything).
            bool defer = !cheatBed && HBG2Features.Bool(HBG2Settings.CooperateLuci)
                         && HBG2Core.ExternalPermanentHealerActive(pawn);
            if (!defer)
            {
                int interval = Mathf.Max(60, (int)(LuciBaseInterval / factor));
                int cd;
                var permCountdown = CountdownsOf(map);
                if (!permCountdown.TryGetValue(pawn, out cd)) cd = interval;
                cd -= ScanInterval;
                if (cd <= 0)
                {
                    TryHealOnePermanent(pawn);
                    cd = interval;
                }
                permCountdown[pawn] = cd;
            }
        }

        // Drain the severity of every "serious lasting condition" the pawn carries (fractures, stroke,
        // paralysis, lung collapse, brain damage, heart attack, …). Rate scales with the bed factor and is
        // strong enough to overcome the conditions that actively worsen, then removes them when nearly gone.
        private static void DriveDownSerious(Pawn pawn, float factor)
        {
            if (HBG2Core.SeriousCurableDefs.Count == 0) return;
            float drop = factor * SeriousCurePerDay * (ScanInterval / TicksPerDayF);

            List<Hediff> toRemove = null;
            var hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h?.def == null) continue;
                if (!HBG2Core.SeriousCurableDefs.Contains(h.def)) continue;
                KitHealKind kd = KitHealth.Kind(h);
                if (kd == KitHealKind.None || kd == KitHealKind.Excluded) continue; // never-tagged, undiagnosed, no-passive-cure and protected conditions: the framework's rule

                h.Severity -= drop;
                if (h.Severity <= Mathf.Max(0.02f, h.def.minSeverity + 0.001f))
                {
                    (toRemove ?? (toRemove = new List<Hediff>())).Add(h);
                }
            }
            if (toRemove != null)
            {
                foreach (var h in toRemove) KitHealth.Cure(h);   // no raw RemoveHediff fallback: a refusal by the classifier stands
            }
        }

        // Cheat bed: undo clinical death. Restore the vital organs to full (so MIFB's organ-failure and
        // heart-arrest locks self-clear on their next worker tick), force-remove any lingering cardiac /
        // clinical-death lock so the pawn isn't re-killed before that tick, and regrow the biggest missing part.
        private static void HandleCheatExtras(Pawn pawn)
        {
            for (int i = 0; i < HBG2Core.VitalPartDefs.Count; i++)
            {
                RestoreVitalParts(pawn, HBG2Core.VitalPartDefs[i]);
            }

            for (int i = 0; i < HBG2Core.CardiacLockDefs.Count; i++)
            {
                HediffDef def = HBG2Core.CardiacLockDefs[i];
                Hediff lockHediff;
                while ((lockHediff = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == def)) != null)
                {
                    pawn.health.RemoveHediff(lockHediff);
                }
            }

            BodyPartRecord part = FindBiggestMissingPart(pawn);
            if (part != null) pawn.health.RestorePart(part);
        }

        private static void TryHealOnePermanent(Pawn pawn)
        {
            // Permanent injuries / scars / chronic + extra internistic conditions (both cheat & Luci-edition).
            var candidates = pawn.health.hediffSet.hediffs.Where(IsCurable).ToList();
            if (candidates.TryRandomElement(out Hediff hediff))
            {
                HealOne(pawn, hediff);
            }
        }

        // Restore every body part of this def back to full so MIFB's organ-failure / clinical-death locks clear
        // themselves. Skips parts that carry a directly-added (bionic/archotech) part so we never delete implants.
        private static void RestoreVitalParts(Pawn pawn, BodyPartDef partDef)
        {
            if (partDef == null) return;
            var allParts = pawn.RaceProps?.body?.AllParts;
            if (allParts == null) return;

            for (int i = 0; i < allParts.Count; i++)
            {
                BodyPartRecord rec = allParts[i];
                if (rec.def != partDef) continue;
                if (pawn.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(rec)) continue;

                if (pawn.health.hediffSet.PartIsMissing(rec))
                {
                    pawn.health.RestorePart(rec);
                    continue;
                }

                // Present but damaged: strip injuries on that part so its health returns to max — but never a
                // regrowing-limb hediff (LHM's Hediff_RegrowingBodyPart is itself a Hediff_Injury on the part).
                var injuries = pawn.health.hediffSet.hediffs
                    .Where(h => h.Part == rec && h is Hediff_Injury && !HBG2Core.IsRegrowing(h)).ToList();
                for (int j = 0; j < injuries.Count; j++) pawn.health.RemoveHediff(injuries[j]);
            }
        }

        private static bool IsCurable(Hediff h)
        {
            if (h?.def == null) return false;
            if (HBG2Core.IsRegrowing(h)) return false;                  // LHM compat: never strip a regrowing limb
            if (KitHealth.Kind(h) == KitHealKind.Excluded) return false; // undiagnosed / no-passive-cure / protected (the framework's rule)
            if (HBG2Core.SeriousCurableDefs.Contains(h.def)) return false; // handled by the strong drain above
            if (h.def.chronic) return true;
            if (HBG2Core.ExtraCurableDefNames.Contains(h.def.defName)) return true;
            return h.IsPermanent();
        }

        private static void HealOne(Pawn pawn, Hediff hediff)
        {
            // Self-relative bite so a scar clears in a similar, predictable number of events regardless of the
            // body part's max HP (the old maxHP*% made big-part scars fade far slower than small-part ones and
            // made chronic diseases effectively never finish). ~9 events to clear a permanent injury; chronic
            // conditions get a gentle-but-real drain.
            float healAmount = hediff.IsPermanent()
                ? Mathf.Max(0.15f, hediff.Severity * 0.12f)
                : Mathf.Max(0.004f, Rand.Gaussian(MeanHeal, HealDev) * 2f);

            bool removed = hediff.Severity - healAmount < 0.01f;
            if (removed)
            {
                pawn.health.RemoveHediff(hediff);
                if (PawnUtility.ShouldSendNotificationAbout(pawn))
                {
                    Messages.Message("MessagePermanentWoundHealed".Translate(
                            "Hospital Beds Gen 2", pawn.LabelShort, hediff.Label, pawn.Named("PAWN")),
                        pawn, MessageTypeDefOf.PositiveEvent);
                }
            }
            else
            {
                hediff.Severity -= healAmount;
            }
        }

        private static BodyPartRecord FindBiggestMissingPart(Pawn pawn)
        {
            BodyPartRecord best = null;
            foreach (Hediff_MissingPart mp in pawn.health.hediffSet.GetMissingPartsCommonAncestors())
            {
                if (mp.Part == null) continue;
                if (pawn.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(mp.Part)) continue;
                if (best == null || mp.Part.coverageAbsWithChildren > best.coverageAbsWithChildren)
                {
                    best = mp.Part;
                }
            }
            return best;
        }
    }
}

namespace HospitalBedsGen2
{
    // The 1.x MapComponent. 1.x saves contain "<li Class="HospitalBedsGen2.HBG2_HealMapComponent" />" in every map (it never had
    // fields), so the class must exist for those saves to load. Registered as a legacy component (HBG2Mod.Register): the framework never
    // writes it again and drops the instances after the load. RimWorld still creates one for a map generated mid-game until the next
    // save strips it, so it does nothing at all.
    public class HBG2_HealMapComponent : MapComponent
    {
        public HBG2_HealMapComponent(Map map) : base(map) { }
    }
}
