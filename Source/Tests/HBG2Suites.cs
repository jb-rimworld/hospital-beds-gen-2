#if JB_TESTS
// In-game suites for Hospital Beds Gen 2 (handoff checks 1-19). Compiled only in test builds (JB_TESTS); never shipped.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace HospitalBedsGen2.Tests
{
    internal static class T
    {
        internal static KitMod K => Framework.Of<HBG2Mod>();
        internal static ThingDef Def(string n) => DefDatabase<ThingDef>.GetNamedSilentFail(n);
        internal static HediffDef Hd(string n) => DefDatabase<HediffDef>.GetNamedSilentFail(n);
        internal static bool RimWardLoaded => KitDetect.IsActive("juliusberger.rimward");   // the framework ignores jbmod's ".slotN"
        internal static DesignationCategoryDef Furniture => DefDatabase<DesignationCategoryDef>.GetNamed("Furniture");

        // Remembers settings and puts them back (the template is the live profile of a global mod).
        internal sealed class Keep
        {
            readonly Dictionary<string, float> vals = new Dictionary<string, float>();
            readonly Dictionary<string, bool> secs = new Dictionary<string, bool>();
            public Keep(params string[] keys) { foreach (var k in keys) vals[k] = K.Get(k); foreach (var s in new[] { HBG2Settings.Healing, HBG2Settings.Beds, HBG2Settings.Cheats }) secs[s] = K.Current.SectionOn(s); }
            public void Restore() { foreach (var kv in vals) K.Set(kv.Key, kv.Value); foreach (var kv in secs) K.Current.SetSection(kv.Key, kv.Value); DefMutator.ApplyAll(); }
        }

        internal static void Set(string key, bool v) { K.Set(key, v); DefMutator.ApplyAll(); }
        internal static void Set(string key, float v) { K.Set(key, v); DefMutator.ApplyAll(); }

        // A w x h patch near the anchor whose cells (and a ring) hold nothing but plants and filth: no item, blueprint, frame or building.
        internal static bool FindSpot(Map map, int w, int h, out CellRect rect)
        {
            rect = default;
            var center = TestCells.Anchor(map);
            foreach (var c in GenRadial.RadialCellsAround(center, 50f, true))
            {
                var r = CellRect.CenteredOn(c, w, h);
                if (!r.ExpandedBy(1).InBounds(map)) continue;
                bool ok = true;
                foreach (var cell in r.ExpandedBy(1))
                {
                    if (!cell.Standable(map) || cell.Fogged(map) || cell.GetThingList(map).Any(x => x.def.category != ThingCategory.Plant && x.def.category != ThingCategory.Filth)) { ok = false; break; }
                    // buildable ground: a bed needs Light, the material and other test buildings Medium (marsh, mud, shallow water: no;
                    // a no-DLC map put the material suite's herbal beds on such ground, 25.11.)
                    var terr = cell.GetTerrain(map);
                    if (terr?.affordances == null || !terr.affordances.Contains(TerrainAffordanceDefOf.Medium)) { ok = false; break; }
                }
                if (ok && TestCells.Reachable(map, center, r.CenterCell)) { rect = r; return true; }
            }
            return false;
        }

        internal static Building_Bed SpawnBed(TestContext t, ThingDef def, ThingDef stuff, QualityCategory q = QualityCategory.Normal)
        {
            if (!FindSpot(t.Map, 4, 4, out var rect)) { t.Check(false, "free 4x4 spot for " + def.defName); return null; }
            if (def.MadeFromStuff && stuff == null) stuff = GenStuff.DefaultStuffFor(def);
            var thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? stuff : null);
            thing.TryGetComp<CompQuality>()?.SetQuality(q, ArtGenerationContext.Colony);
            thing.SetFaction(Faction.OfPlayer);
            return GenSpawn.Spawn(thing, rect.CenterCell, t.Map, Rot4.North) as Building_Bed;
        }

        internal static Pawn NewPatient(TestContext t)
        {
            var p = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            GenSpawn.Spawn(p, t.FreeCellNearCenter(), t.Map);
            if (p.playerSettings != null) p.playerSettings.medCare = MedicalCareCategory.NoCare;   // nobody tends: only natural healing
            foreach (var h in p.health.hediffSet.hediffs.ToList()) if (h.def.isBad && !(h is Hediff_MissingPart)) p.health.RemoveHediff(h);
            return p;
        }

        internal static Hediff Add(Pawn p, HediffDef def, float sev, BodyPartRecord part = null)
        {
            var h = HediffMaker.MakeHediff(def, p, part);
            h.Severity = sev;
            p.health.AddHediff(h, part);
            return p.health.hediffSet.hediffs.FirstOrDefault(x => x.def == def && (part == null || x.Part == part)) ?? h;
        }

        internal static Hediff Ensure(Pawn p, HediffDef def, float sev)
        {
            var h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null) return Add(p, def, sev);
            h.Severity = sev; return h;
        }

        // As a doctor would: vanilla's TuckIntoBed (job + mind state), else a downed pawn falls back to Wait_Downed at once.
        // Patients get NoCare (nobody tends, only natural healing), which rules out medical beds: so the bed becomes the patient's own.
        internal static void Tuck(Pawn p, Building_Bed bed)
        {
            if (bed.Medical) bed.Medical = false;
            // A colonist of the test colony may walk to a free bed and reserve it first: that reservation would make LayDown fail with a
            // red "Could not reserve" (no-DLC run, and 25.11. with all DLCs). The bed is the patient's alone: claim it FIRST (a colonist
            // whose job ends below picks its next job at once and must not pick this bed), then end the others' jobs on it and release
            // every reservation of it, and only then tuck the patient in.
            foreach (var other in bed.OwnersForReading.Where(o => o != p).ToList()) bed.CompAssignableToPawn.ForceRemovePawn(other);
            p.ownership.ClaimBedIfNonMedical(bed);
            for (int i = 0; i < 3; i++)
            {
                foreach (var other in bed.Map?.mapPawns.AllPawnsSpawned.Where(o => o != p && o.CurJob != null && o.CurJob.AnyTargetIs(bed)).ToList() ?? new List<Pawn>())
                    other.jobs.EndCurrentJob(JobCondition.InterruptForced);
                bed.Map?.reservationManager.ReleaseAllForTarget(bed);
                if (bed.Map == null || bed.Map.reservationManager.FirstRespectedReserver(bed, p) == null) break;
            }
            RestUtility.TuckIntoBed(bed, p, p, false);
        }

        internal static string WhyNotInBed(Pawn p, Building_Bed bed)
        {
            var m = bed.Map;
            var res = m?.reservationManager.FirstRespectedReserver(bed, p);
            var occ = bed.CurOccupants.Where(o => o != p).Select(o => o.LabelShort + "/" + o.CurJobDef?.defName).ToList();
            var on = m?.mapPawns.AllPawnsSpawned.Where(o => o != p && bed.OccupiedRect().Contains(o.Position)).Select(o => o.LabelShort + "/" + o.CurJobDef?.defName).ToList() ?? new List<string>();
            return "canUseNow=" + RestUtility.CanUseBedNow(bed, p, false) + " reserver=" + (res?.LabelShort ?? "-") + "/" + (res?.CurJobDef?.defName ?? "-")
                + " occupants=[" + string.Join(",", occ) + "] standingOn=[" + string.Join(",", on) + "] owners=[" + string.Join(",", bed.OwnersForReading.Select(o => o.LabelShort)) + "]"
                + " medical=" + bed.Medical + " forbidden=" + bed.IsForbidden(p) + " patientJob=" + p.CurJobDef?.defName + " patientBed=" + p.CurrentBed()?.ThingID + " downed=" + p.Downed;
        }

        internal static BodyPartRecord Torso(Pawn p) => p.RaceProps.body.corePart;

        internal static void Clean(params Thing[] things) { foreach (var x in things) if (x != null && !x.Destroyed) x.Destroy(); }

        internal static void ClearAllBeds(Map map)
        {
            foreach (var d in HBG2Core.BedDefs) foreach (var b in map.listerThings.ThingsOfDef(d).ToList()) b.Destroy();
        }

        internal static List<Designator> FurnitureDesignators() => Furniture.AllResolvedDesignators;

        internal static List<Designator_Dropdown> OurDropdowns() => FurnitureDesignators().OfType<Designator_Dropdown>()
            .Where(d => d.Elements.Count > 0 && d.Elements.All(e => HBG2Core.IsGen2Bed((e as Designator_Build)?.PlacingDef as ThingDef))).ToList();

        internal static List<Designator_Build> OurFlat() => FurnitureDesignators().OfType<Designator_Build>()
            .Where(b => HBG2Core.IsGen2Bed(b.PlacingDef as ThingDef)).ToList();

        internal static int FloatMenus() => Find.WindowStack.Windows.Count(w => w is FloatMenu);
        internal static void CloseFloatMenus() { foreach (var w in Find.WindowStack.Windows.Where(w => w is FloatMenu).ToList()) Find.WindowStack.TryRemove(w, false); }

        internal static int OurLetters() => Find.LetterStack.LettersListForReading.Count(l => l.Label == "HBG2.Letter.Label".Translate().ToString());
    }

    // 1, 3, 4: four groups, no flat buttons, research gating, cheats hidden, mid-game toggle back and forth.
    sealed class GroupsSuite : KitTestSuite
    {
        public override string Name => "hbg2.groups";
        public override string Section => HBG2Settings.Beds;
        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.BuildMenuGroups, HBG2Settings.ShowCheats, HBG2Settings.CheatBed);
            t.Check(HBG2Features.MaterialMenuPatched, "the framework's material-menu patch is applied");
            t.Check(HBG2Features.IsOn(HBG2Area.BuildMenuGroups), "groups on by default");
            var drops = T.OurDropdowns();
            t.Check(drops.Count == 4, "four Gen 2 dropdowns in Furniture (" + drops.Count + ")");
            t.Check(T.OurFlat().Count == 0, "no flat Gen 2 bed button (" + T.OurFlat().Count + ")");
            string[] heads = { "HBG2_BedHerbal", "HBG2_BedHerbalDouble", "HBG2_BedHerbalRoyal", "HBG2_AnimalHerbal" };
            foreach (var h in heads)
                t.Check(drops.Count(d => d.Elements.Any(e => (e as Designator_Build)?.PlacingDef?.defName == h)) == 1, "exactly one group holds " + h);
            int elems = drops.Sum(d => d.Elements.Count);
            t.Check(elems == 14, "the groups hold all 14 beds (" + elems + ")");
            var wrong = new List<string>(); int seen = 0;
            foreach (var d in drops)
                foreach (var e in d.Elements.OfType<Designator_Build>())
                {
                    var def = (ThingDef)e.PlacingDef;
                    bool cheat = def.GetModExtension<HBG2BedExtension>().isCheatBed;
                    bool want = !cheat && def.IsResearchFinished;
                    seen++;
                    if (e.Visible != want) wrong.Add(def.defName + " visible " + e.Visible + ", expected " + want + " (research " + def.IsResearchFinished + ")");
                }
            t.Check(seen == 14 && wrong.Count == 0, "every flyout entry (" + seen + ") is visible exactly when researched; miracle beds hidden while cheats are off" + (wrong.Count > 0 ? ": " + string.Join("; ", wrong) : ""));
            var hb = T.FurnitureDesignators().SelectMany(d => d is Designator_Dropdown dd ? dd.Elements : new List<Designator> { d }).OfType<Designator_Build>().FirstOrDefault(b => b.PlacingDef?.defName == "HospitalBed");
            t.Check(hb != null && !hb.Visible, "vanilla hospital bed is hidden (designator kept, gate says no)");

            T.Set(HBG2Settings.BuildMenuGroups, false);
            yield return 1;
            t.Check(T.OurDropdowns().Count == 0 && T.OurFlat().Count == 14, "groups off mid-game: 14 flat buttons (" + T.OurFlat().Count + "), no group");
            T.Set(HBG2Settings.BuildMenuGroups, true);
            yield return 1;
            t.Check(T.OurDropdowns().Count == 4 && T.OurFlat().Count == 0, "groups on again: four groups");

            T.Set(HBG2Settings.ShowCheats, true); T.Set(HBG2Settings.CheatBed, true);
            var cheatDes = T.OurDropdowns().SelectMany(d => d.Elements).OfType<Designator_Build>().Where(b => ((ThingDef)b.PlacingDef).GetModExtension<HBG2BedExtension>().isCheatBed).ToList();
            t.Check(cheatDes.Count == 2 && cheatDes.All(b => b.Visible), "cheats shown + miracle bed on: both miracle beds visible in their groups");
            keep.Restore();
            yield return 1;
            t.Check(cheatDes.All(b => !b.Visible), "cheats back off: miracle beds hidden again");
        }
    }

    // 2, 3: each group opens the material menu once, the pick is remembered, the blueprint uses the material, colonists build it.
    sealed class MaterialSuite : KitTestSuite
    {
        public override string Name => "hbg2.material";
        public override string Section => HBG2Settings.Beds;
        public override int MaxTicks => 40000;
        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            var wood = ThingDefOf.WoodLog;
            if (!T.FindSpot(map, 5, 5, out var store)) { t.Check(false, "room for materials"); yield break; }
            var spawned = new List<Thing>();
            void Put(ThingDef d, int n) { while (n > 0) { var x = ThingMaker.MakeThing(d); x.stackCount = Math.Min(n, d.stackLimit); n -= x.stackCount; GenPlace.TryPlaceThing(x, store.CenterCell, map, ThingPlaceMode.Near, out var placed); spawned.Add(placed); } }
            Put(wood, 900); Put(ThingDefOf.MedicineHerbal, 80); Put(ThingDefOf.Gold, 200);
            foreach (var d in new[] { "HBG2_BedHerbal", "HBG2_BedHerbalDouble", "HBG2_BedHerbalRoyal", "HBG2_AnimalHerbal" })
                foreach (var c in T.Def(d).CostList ?? new List<ThingDefCountClass>()) if (c.thingDef != ThingDefOf.MedicineHerbal && c.thingDef != ThingDefOf.Gold) Put(c.thingDef, c.count * 2);
            map.areaManager.Home[store.CenterCell] = true;
            var research = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("ComplexFurniture");
            if (research != null && !research.IsFinished) Find.ResearchManager.FinishProject(research, false, null, false);
            yield return 1;

            var blueprints = new List<Blueprint_Build>();
            foreach (var drop in T.OurDropdowns().OrderBy(d => d.Order))
            {
                var e = drop.Elements.OfType<Designator_Build>().FirstOrDefault(b => ((ThingDef)b.PlacingDef).defName.Contains("Herbal"));
                if (e == null) { t.Check(false, "a herbal bed in every group"); continue; }
                string name = e.PlacingDef.defName;
                T.CloseFloatMenus();
                var act = Traverse.Create(drop).Method("GetDesignatorSelectAction", new[] { typeof(Event), typeof(Designator) }).GetValue<Action>(new Event(), e);
                act();
                var menus = Find.WindowStack.Windows.OfType<FloatMenu>().ToList();
                t.Check(menus.Count == 1, name + ": exactly one material menu opened (" + menus.Count + ")");
                var opts = menus.Count == 0 ? new List<FloatMenuOption>() : Traverse.Create(menus[0]).Field("options").GetValue<List<FloatMenuOption>>();
                var labels = opts.Select(o => o.Label).ToList();
                var woodOpt = opts.FirstOrDefault(o => o.Label.ToLowerInvariant().Contains(wood.LabelAsStuff.ToLowerInvariant()));
                t.Check(woodOpt != null, name + ": the menu offers wood (" + string.Join(" | ", labels.Take(6)) + ")");
                t.Check(opts.All(o => { var s = Traverse.Create(o).Field("shownItem").GetValue<ThingDef>(); return s == null || map.listerThings.ThingsOfDef(s).Count > 0; }), name + ": only materials present on the map are listed");
                woodOpt?.action?.Invoke();
                T.CloseFloatMenus();
                t.Check(Find.DesignatorManager.SelectedDesignator == e && e.StuffDef == wood, name + ": the bed is selected with wood (" + e.StuffDef?.defName + ")");
                t.Check(Traverse.Create(drop).Field("activeDesignator").GetValue<Designator>() == e, name + ": the group button now shows this bed");
                if (!T.FindSpot(map, 4, 4, out var spot)) { t.Check(false, "room for " + name); continue; }
                var acc = e.CanDesignateCell(spot.CenterCell);
                t.Check(acc.Accepted, name + ": can be placed (" + acc.Reason + ")");
                if (acc.Accepted) e.DesignateSingleCell(spot.CenterCell);
                Find.DesignatorManager.Deselect();
                var bp = spot.CenterCell.GetThingList(map).OfType<Blueprint_Build>().FirstOrDefault(b => b.def.entityDefToBuild == e.PlacingDef);
                t.Check(bp != null && bp.stuffToUse == wood, name + ": blueprint made of wood (" + bp?.stuffToUse?.defName + ")");
                if (bp != null) blueprints.Add(bp);
                yield return 1;
            }

            // a second pick from the same group reopens the menu (the group remembers the bed, not a skipped menu)
            var first = T.OurDropdowns().FirstOrDefault();
            if (first != null)
            {
                var e = first.Elements.OfType<Designator_Build>().First(b => b.Visible);
                var act = Traverse.Create(first).Method("GetDesignatorSelectAction", new[] { typeof(Event), typeof(Designator) }).GetValue<Action>(new Event(), e);
                act();
                t.Check(T.FloatMenus() == 1, "re-picking reopens the material menu once");
                T.CloseFloatMenus(); Find.DesignatorManager.Deselect();
            }

            // real construction: colonists haul wood (and medicine, gold) to the frames and build
            var builders = map.mapPawns.FreeColonistsSpawned.Where(p => !p.Downed && p.workSettings != null && !p.WorkTypeIsDisabled(WorkTypeDefOf.Construction)).ToList();
            foreach (var p in builders) { p.skills.GetSkill(SkillDefOf.Construction).Level = 12; p.workSettings.SetPriority(WorkTypeDefOf.Construction, 1); }
            t.Check(builders.Count > 0, builders.Count + " builder(s)");
            var targets = blueprints.Select(b => (pos: b.Position, def: (ThingDef)b.def.entityDefToBuild)).ToList();
            int waited = 0;
            while (waited < 36000)
            {
                yield return 500; waited += 500;
                if (targets.All(x => x.pos.GetThingList(map).Any(th => th.def == x.def))) break;
            }
            foreach (var x in targets)
            {
                var built = x.pos.GetThingList(map).FirstOrDefault(th => th.def == x.def);
                if (built == null) t.Note(x.def.defName + " at " + x.pos + " holds: " + string.Join(", ", x.pos.GetThingList(map).Select(th => th.def.defName + (th is Frame f ? " (frame, work " + f.workDone.ToString("0") + ", " + string.Join("/", f.TotalMaterialCost().Select(c => c.thingDef.defName + " " + f.resourceContainer.TotalStackCountOfDef(c.thingDef) + "/" + c.count)) + ")" : ""))));
                t.Check(built != null && built.Stuff == wood, x.def.defName + ": built by a colonist from wood after " + waited + " ticks (" + (built?.Stuff?.defName ?? "not built") + ")");
            }
            T.ClearAllBeds(map);
            foreach (var s in spawned) if (s != null && !s.Destroyed) s.Destroy();
            foreach (var bp in blueprints) T.Clean(bp);
        }
    }

    // 6, 7, 16 + RimWard: anaesthesia and lactation never sped up, injury healing x tier, the deny list classification.
    sealed class RecoverySuite : KitTestSuite
    {
        public override string Name => "hbg2.recovery";
        public override string Section => HBG2Settings.Healing;
        public override int MaxTicks => 20000;
        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.WidenedRecovery);
            var anest = T.Hd("Anesthetic");
            // classification (7)
            t.Check(anest != null && !HBG2Core.MayAccelerateRecovery(anest), "Anesthetic is never sped up");
            var lact = T.Hd("Lactating");
            if (ModsConfig.BiotechActive) t.Check(lact != null && !HBG2Core.MayAccelerateRecovery(lact), "Lactating is never sped up");
            else t.Check(lact == null, "no Lactating def without Biotech");
            foreach (var n in new[] { "AlcoholHigh", "PsychiteHigh" }) { var d = T.Hd(n); if (d != null) t.Check(!HBG2Core.MayAccelerateRecovery(d), n + " (a high) is never sped up"); }
            T.Set(HBG2Settings.WidenedRecovery, false);
            foreach (var n in new[] { "FoodPoisoning", "DrugOverdose", "PsychiteAddiction", "PsychiteTolerance" }) { var d = T.Hd(n); if (d != null) t.Check(!HBG2Core.MayAccelerateRecovery(d), n + ": not sped up with the setting off"); }
            T.Set(HBG2Settings.WidenedRecovery, true);
            foreach (var n in new[] { "FoodPoisoning", "DrugOverdose", "PsychiteAddiction", "PsychiteTolerance" }) { var d = T.Hd(n); if (d != null) t.Check(HBG2Core.MayAccelerateRecovery(d), n + ": sped up with the setting on"); }
            t.Check(!HBG2Core.MayAccelerateRecovery(anest), "Anesthetic still not sped up with the setting on");
            T.Set(HBG2Settings.WidenedRecovery, false);

            // real ticks: the same patient, first in a vanilla hospital bed, then in a Normal herbal Gen 2 bed
            var vanilla = T.SpawnBed(t, T.Def("HospitalBed"), null);
            var gen2 = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), ThingDefOf.WoodLog);
            var p = T.NewPatient(t);
            if (vanilla == null || gen2 == null) yield break;
            var bruiseDef = DefDatabase<HediffDef>.GetNamed("Bruise");
            var torso = T.Torso(p);
            T.Add(p, anest, 1f);
            var bruise = T.Add(p, bruiseDef, 14f, torso);
            var hangDef = T.Hd("Hangover");
            bool hangSped = hangDef != null && HBG2Core.MayAccelerateRecovery(hangDef);
            const int span = 6000;
            float[] Run1(Building_Bed bed, out bool inBed)
            {
                T.Ensure(p, anest, 1f);
                bruise = p.health.hediffSet.hediffs.FirstOrDefault(h => h.def == bruiseDef) ?? T.Add(p, bruiseDef, 14f, torso);
                bruise.Severity = 14f;
                if (hangSped) T.Ensure(p, hangDef, 0.9f);
                T.Tuck(p, bed);
                inBed = p.CurrentBed() == bed;
                return new[] { p.health.hediffSet.GetFirstHediffOfDef(anest)?.Severity ?? 0f, bruise.Severity, hangSped ? p.health.hediffSet.GetFirstHediffOfDef(hangDef)?.Severity ?? 0f : 0f };
            }
            float[] Now() => new[] { p.health.hediffSet.GetFirstHediffOfDef(anest)?.Severity ?? 0f, p.health.hediffSet.hediffs.FirstOrDefault(h => h.def == bruiseDef)?.Severity ?? 0f, hangSped ? p.health.hediffSet.GetFirstHediffOfDef(hangDef)?.Severity ?? 0f : 0f };

            var v0 = Run1(vanilla, out bool inV);
            t.Check(inV, "the patient lies in the vanilla hospital bed");
            yield return span;
            var v1 = Now(); bool stillV = p.CurrentBed() == vanilla;
            var g0 = Run1(gen2, out bool inG);
            // another colonist can still stand in the way for a tick (all-DLC run 25.11.: the patient was not in the bed, no error):
            // say why, then try again a few ticks later
            for (int i = 0; i < 5 && !inG; i++)
            {
                t.Note("tuck into the Gen 2 bed failed (try " + (i + 1) + "): " + T.WhyNotInBed(p, gen2));
                yield return 1;
                g0 = Run1(gen2, out inG);
            }
            t.Check(inG, "the patient lies in the Gen 2 herbal bed");
            yield return span;
            var g1 = Now(); bool stillG = p.CurrentBed() == gen2;
            t.Check(stillV && stillG, "the patient stayed in bed through both phases (" + stillV + ", " + stillG + ")");

            float aV = v0[0] - v1[0], aG = g0[0] - g1[0];
            t.Check(aV > 0f && Mathf.Abs(aG - aV) <= 0.02f * aV + 1e-5f, "anaesthesia wears off exactly as fast as in a vanilla bed (" + aV.ToString("0.0000") + " vs " + aG.ToString("0.0000") + " per " + span + " ticks)" + (T.RimWardLoaded ? " with RimWard loaded" : ""));
            float bV = v0[1] - v1[1], bG = g0[1] - g1[1];
            float factor = HBG2Core.WoundFactor(gen2);
            float vHeal = 12f + (T.Def("HospitalBed").building?.bed_healPerDay ?? 0f), gHeal = 12f + gen2.def.building.bed_healPerDay;
            float want = factor * gHeal / vHeal, got = bV > 0 ? bG / bV : 0f;
            t.Check(bV > 0f && Mathf.Abs(got - want) <= 0.15f * want, "bruise heals x" + got.ToString("0.00") + " against the vanilla bed (expected x" + want.ToString("0.00") + ": tier factor " + factor.ToString("0.0") + ", bed rates " + gHeal + "/" + vHeal + ")");
            if (hangSped)
            {
                float hV = v0[2] - v1[2], hG = g0[2] - g1[2];
                t.Check(hV > 0f && Mathf.Abs(hG / hV - factor) <= 0.15f * factor, "Hangover (an allowed recovery) is sped up x" + (hV > 0 ? hG / hV : 0f).ToString("0.00") + " (tier x" + factor.ToString("0.0") + ")");
            }
            else t.Note("Hangover is not a sped-up recovery here (def missing or denied): ratio check skipped");
            T.Clean(p, vanilla, gen2);
            keep.Restore();
        }
    }

    // 8, 9, 12: inspect block, info card rows equal the settings, mode line, new-bed mode.
    sealed class ReadoutSuite : KitTestSuite
    {
        public override string Name => "hbg2.readout";
        public override string Section => HBG2Settings.Beds;
        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.WoundKey(0), HBG2Settings.NewBedsMedical, HBG2Settings.InspectReadout, HBG2Settings.ShowCheats, HBG2Settings.CheatBed);
            var wood = ThingDefOf.WoodLog;
            var bed = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), wood, QualityCategory.Good);
            if (bed == null) yield break;
            var comp = bed.GetComp<CompHBG2Info>();
            float q = HBG2Core.QualityMult(bed);
            float w = HBG2Features.Wound(0) * q, inf = HBG2Features.Infection(0) * q;
            string s = comp.CompInspectStringExtra() ?? "";
            t.Check(s.Contains("HBG2.Inspect.Header".Translate(HBG2Core.TierLabel(bed.def)).ToString()), "inspect header names the tier");
            t.Check(s.Contains("x" + w.ToString("0.0")) && s.Contains("x" + inf.ToString("0.0")), "inspect factors equal the settings x quality (x" + w.ToString("0.0") + ", x" + inf.ToString("0.0") + ")");
            t.Check(q > 1f && s.Contains(q.ToString("0.00")), "good quality factor " + q.ToString("0.00") + " shown as included");
            t.Check(bed.Medical && s.Contains("HBG2.Inspect.ModeMedical".Translate().ToString()), "a new single bed is a ward bed and says so");
            bed.Medical = false;
            t.Check((comp.CompInspectStringExtra() ?? "").Contains("HBG2.Inspect.ModePersonal".Translate().ToString()), "mode line follows the Medical button");
            bed.Medical = true;

            var p = T.NewPatient(t);
            T.Add(p, T.Hd("Anesthetic"), 1f);
            T.Add(p, DefDatabase<HediffDef>.GetNamed("Bruise"), 3f, T.Torso(p));
            T.Tuck(p, bed);
            yield return 1;
            t.Check((comp.CompInspectStringExtra() ?? "").Contains(p.LabelShortCap), "\"Healing now\" names the patient");

            List<StatDrawEntry> Rows(StatRequest req) => ((CompProperties_HBG2Info)comp.props).SpecialDisplayStats(req).ToList();
            var rows = Rows(StatRequest.For(bed));
            t.Check(rows.Count == 3, "info card of a built bed: 3 rows (" + rows.Count + ")");
            t.Check(rows.Any(r => r.ValueString == "x" + w.ToString("0.0")) && rows.Any(r => r.ValueString == "x" + inf.ToString("0.0")), "built card values equal the inspect values");
            var unbuilt = Rows(StatRequest.For(bed.def, wood));
            t.Check(unbuilt.Count == 3 && unbuilt.Any(r => r.ValueString == "x" + HBG2Features.Wound(0).ToString("0.0")), "card of the unbuilt bed shows the tier factor (x" + HBG2Features.Wound(0).ToString("0.0") + ")");
            T.Set(HBG2Settings.WoundKey(0), 7.5f);
            t.Check(Rows(StatRequest.For(bed.def, wood)).Any(r => r.ValueString == "x7.5"), "card follows a changed setting (x7.5)");
            t.Check((comp.CompInspectStringExtra() ?? "").Contains("x" + (7.5f * q).ToString("0.0")), "inspect follows a changed setting");
            T.Set(HBG2Settings.InspectReadout, false);
            t.Check(comp.CompInspectStringExtra() == null && Rows(StatRequest.For(bed)).Count == 0, "readout off: no inspect block, no card rows");
            T.Set(HBG2Settings.InspectReadout, true);
            T.Set(HBG2Settings.ShowCheats, true); T.Set(HBG2Settings.CheatBed, true);
            var cheatCard = Rows(StatRequest.For(T.Def("HBG2_CheatBed"), wood));
            t.Check(cheatCard.Any(r => r.ValueString == "HBG2.Stat.On".Translate().ToString()), "miracle bed card: permanent cure On");

            // 12: new-bed mode
            var dbl = T.SpawnBed(t, T.Def("HBG2_BedHerbalDouble"), wood);
            var royal = T.SpawnBed(t, T.Def("HBG2_BedHerbalRoyal"), wood);
            var animal = T.SpawnBed(t, T.Def("HBG2_AnimalHerbal"), wood);
            t.Check(dbl.Medical && !royal.Medical && animal.Medical, "defaults: double ward, royal personal, animal medical (" + dbl.Medical + ", " + royal.Medical + ", " + animal.Medical + ")");
            T.Set(HBG2Settings.NewBedsMedical, false);
            var single2 = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), wood);
            t.Check(!single2.Medical && dbl.Medical, "setting off: a new single starts personal, the double built before stays a ward bed");
            T.Clean(p, bed, dbl, royal, animal, single2);
            keep.Restore();
        }
    }

    // 10: descriptions without fixed numbers.
    sealed class DescSuite : KitTestSuite
    {
        public override string Name => "hbg2.desc";
        public override IEnumerable<int> Run(TestContext t)
        {
            var rx = new System.Text.RegularExpressions.Regex(@"\d+(\.\d+)?\s*x\b|\bx\s*\d|~\s*\d|\d+\s*%");
            var bad = HBG2Core.BedDefs.Where(d => rx.IsMatch(d.description ?? "")).Select(d => d.defName).ToList();
            t.Check(HBG2Core.BedDefs.Count == 14, "14 Gen 2 bed defs (" + HBG2Core.BedDefs.Count + ")");
            t.Check(bad.Count == 0, "no description carries a fixed healing number" + (bad.Count > 0 ? ": " + string.Join(", ", bad) : ""));
            t.Check(HBG2Core.BedDefs.Where(d => d.GetModExtension<HBG2BedExtension>().isCheatBed).All(d => d.tradeability == Tradeability.None), "miracle beds are never tradeable");
            yield return 1;
        }
    }

    // 11: the first-bed letter, exactly once per game, never after a load or in a joined save with beds.
    sealed class LetterSuite : KitTestSuite
    {
        public override string Name => "hbg2.letter";
        public override string Section => HBG2Settings.Beds;
        public override IEnumerable<int> Run(TestContext t)
        {
            T.ClearAllBeds(t.Map);
            HBG2SaveData.firstBedLetterShown = false;
            int l0 = T.OurLetters();
            var a = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), ThingDefOf.WoodLog);
            yield return 1;
            t.Check(T.OurLetters() == l0 + 1, "first Gen 2 bed: one letter");
            var letter = Find.LetterStack.LettersListForReading.LastOrDefault(l => l.Label == "HBG2.Letter.Label".Translate().ToString()) as ChoiceLetter;
            string key = "HBG2.Letter.Body.Medical" + (HBG2SaveData.UseButtonShown ? ".RimWard" : "");
            t.Check(letter != null && letter.Text.ToString() == key.Translate(a.LabelCap).ToString(), "letter text matches the ward default (" + key + ")");
            var b = T.SpawnBed(t, T.Def("HBG2_AnimalHerbal"), ThingDefOf.WoodLog);
            yield return 1;
            t.Check(T.OurLetters() == l0 + 1, "second bed: no second letter");
            HBG2SaveData.firstBedLetterShown = false;
            b.GetComp<CompHBG2Info>().PostSpawnSetup(true);
            t.Check(T.OurLetters() == l0 + 1, "a bed respawning after a load raises no letter");
            HBG2SaveData.OnGameReady(true);
            t.Check(HBG2SaveData.firstBedLetterShown, "a save that joins with Gen 2 beds on a map counts as 'letter shown'");
            var c = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), ThingDefOf.WoodLog);
            yield return 1;
            t.Check(T.OurLetters() == l0 + 1, "and building one there raises none");
            T.Clean(a, b, c);

            // The text explains how single and double beds start, whatever the first bed is (review finding 3).
            string Body(bool medical, Thing bed) => ("HBG2.Letter.Body." + (medical ? "Medical" : "Personal") + (HBG2SaveData.UseButtonShown ? ".RimWard" : "")).Translate(bed.LabelCap).ToString();
            ChoiceLetter Last() => Find.LetterStack.LettersListForReading.LastOrDefault(l => l.Label == "HBG2.Letter.Label".Translate().ToString()) as ChoiceLetter;
            var keep = new T.Keep(HBG2Settings.NewBedsMedical);
            foreach (var (defName, setting) in new[] { ("HBG2_BedHerbalRoyal", true), ("HBG2_AnimalHerbal", true), ("HBG2_AnimalHerbal", false), ("HBG2_BedHerbalRoyal", false) })
            {
                T.Set(HBG2Settings.NewBedsMedical, setting);
                T.ClearAllBeds(t.Map);
                HBG2SaveData.firstBedLetterShown = false;
                int before = T.OurLetters();
                var first = T.SpawnBed(t, T.Def(defName), ThingDefOf.WoodLog);
                yield return 1;
                var l = Last();
                t.Check(T.OurLetters() == before + 1 && l != null && l.Text.ToString() == Body(setting, first),
                    "first bed " + defName + " with ward default " + setting + ": letter says singles start " + (setting ? "as ward beds" : "personal"));
                T.Clean(first);
            }
            keep.Restore();
            HBG2SaveData.firstBedLetterShown = true;
        }
    }

    // Review finding 2: a moved Gen 2 bed keeps its mode and owners (vanilla re-applies the def default on reinstall).
    sealed class MoveSuite : KitTestSuite
    {
        public override string Name => "hbg2.move";
        public override string Section => HBG2Settings.Beds;
        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.NewBedsMedical);
            var map = t.Map;
            var wood = ThingDefOf.WoodLog;
            foreach (bool setting in new[] { true, false })
            {
                T.Set(HBG2Settings.NewBedsMedical, setting);
                foreach (bool wasMedical in new[] { false, true })
                {
                    var bed = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), wood);
                    if (bed == null) yield break;
                    t.Check(bed.Medical == setting, "a new single starts " + (setting ? "ward" : "personal") + " with the setting " + setting);
                    bed.Medical = wasMedical;
                    Pawn owner = null;
                    if (!wasMedical)
                    {
                        owner = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                        GenSpawn.Spawn(owner, t.FreeCellNearCenter(), map);
                        bed.CompAssignableToPawn.TryAssignPawn(owner);
                    }
                    string what = (wasMedical ? "ward" : "personal") + " bed, setting " + setting;
                    var mini = bed.MakeMinified();
                    t.Check(mini != null && !bed.Spawned, what + ": minified");
                    if (!T.FindSpot(map, 4, 4, out var spot)) { t.Check(false, "room to reinstall"); yield break; }
                    GenSpawn.Spawn(mini, spot.CenterCell, map);
                    yield return 1;
                    // reinstall the way a colonist's install job does it
                    var inner = mini.InnerThing; mini.InnerThing = null; mini.Destroy();
                    if (!T.FindSpot(map, 4, 4, out var spot2)) { t.Check(false, "room to reinstall"); yield break; }
                    var back = GenSpawn.Spawn(inner, spot2.CenterCell, map, Rot4.North) as Building_Bed;
                    yield return 1;
                    t.Check(back == bed && back.Medical == wasMedical, what + ": reinstalled bed is still " + (wasMedical ? "a ward bed" : "personal") + " (Medical " + back?.Medical + ")");
                    if (owner != null) t.Check(back != null && back.OwnersForReading.Contains(owner), what + ": the owner is still assigned");
                    T.Clean(back, owner);
                }
            }
            keep.Restore();
        }
    }

    // 13, 14: Ideology sleep-accelerator link, Biotech birth bonus; present with the DLC, absent (and harmless) without.
    sealed class DlcSuite : KitTestSuite
    {
        public override string Name => "hbg2.dlc";
        public override IEnumerable<int> Run(TestContext t)
        {
            var single = T.Def("HBG2_BedHerbal");
            var links = single.GetCompProperties<CompProperties_AffectedByFacilities>()?.linkableFacilities ?? new List<ThingDef>();
            var acc = T.Def("SleepAccelerator");
            if (ModsConfig.IdeologyActive)
            {
                t.Check(acc != null && links.Contains(acc), "Ideology: Gen 2 beds list the sleep accelerator as linkable");
                t.Check(HBG2Core.BedDefs.Where(d => d.building.bed_humanlike).All(d => d.GetCompProperties<CompProperties_AffectedByFacilities>().linkableFacilities.Contains(acc)), "every human Gen 2 bed links it");
            }
            else t.Check(acc == null && links.All(x => x != null), "no Ideology: no sleep accelerator, no empty link entry");
            var royalBed = T.Def("HBG2_BedHerbalRoyal");
            bool listed = DefDatabase<RoyalTitleDef>.AllDefs.Any(rt => rt.bedroomRequirements != null && rt.bedroomRequirements.OfType<RoomRequirement_ThingAnyOf>().Any(q => q.things != null && q.things.Contains(royalBed)));
            if (ModsConfig.RoyaltyActive) t.Check(listed, "Royalty: royal Gen 2 beds count as royal beds for titles");
            else t.Check(!listed, "no Royalty: the royal-bed patch is skipped without an error");
            var stat = DefDatabase<StatDef>.GetNamedSilentFail("BirthRitualQualityOffset");
            if (ModsConfig.BiotechActive)
            {
                float V(string n) => T.Def(n).statBases.FirstOrDefault(s => s.stat == stat)?.value ?? -1f;
                float vHosp = V("HospitalBed");
                t.Check(stat != null && V("HBG2_BedHerbal") >= vHosp && V("HBG2_BedHerbal") == 5f && V("HBG2_BedRobotic") == 8f && V("HBG2_BedCyber") == 12f && V("HBG2_CheatBed") == 20f && V("HBG2_CheatBedDouble") == 20f,
                    "Biotech: birth ritual quality 5 / 8 / 12 (Herbal at least the vanilla hospital bed's " + vHosp + "), miracle beds 20");
            }
            else t.Check(stat == null && HBG2Core.BedDefs.All(d => d.statBases.All(s => s.stat != null)), "no Biotech: no birth stat and no broken stat entry");
            yield return 1;
        }
    }

    // 15: the note on the vanilla research project; vitals monitors stay reachable; off restores the text and the vanilla bed.
    sealed class ResearchSuite : KitTestSuite
    {
        public override string Name => "hbg2.research";
        public override string Section => HBG2Settings.Beds;
        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.HideVanillaBed);
            var proj = DefDatabase<ResearchProjectDef>.GetNamed("HospitalBed");
            string note = "HBG2.ResearchNote".Translate().ToString();
            T.Set(HBG2Settings.HideVanillaBed, true);
            t.Check(proj.description.EndsWith(note), "project \"Hospital bed\" ends with the Gen 2 note");
            var vitals = T.Def("VitalsMonitor");
            t.Check(vitals?.researchPrerequisites?.Contains(proj) == true || DefDatabase<ResearchProjectDef>.AllDefs.Any(r => r.prerequisites?.Contains(proj) == true), "the project still leads on (vitals monitor)");
            t.Check(!HBG2Features.MayBuild(T.Def("HospitalBed")), "vanilla bed not placeable while hidden");
            T.Set(HBG2Settings.HideVanillaBed, false);
            t.Check(!proj.description.Contains(note), "setting off: note gone");
            t.Check(HBG2Features.MayBuild(T.Def("HospitalBed")), "setting off: the vanilla hospital bed can be built again");
            T.Set(HBG2Settings.HideVanillaBed, true);
            t.Check(proj.description.EndsWith(note) && proj.description.IndexOf(note) == proj.description.LastIndexOf(note), "back on: the note once, not twice");
            keep.Restore();
            yield return 1;
        }
    }

    // 15b (2.2.0): research is off by default: the 12 beds open with the colony's tech level, Research mode gives the vanilla gate back,
    // no preset touches the mode, the vanilla project's note (group "research") is not disturbed by the gate (group "researchgate").
    sealed class ResearchGateSuite : KitTestSuite
    {
        public override string Name => "hbg2.researchgate";
        public override string Section => HBG2Settings.Beds;

        static string Expected(ThingDef d)
        {
            string n = d.defName;
            if (n.Contains("Herbal")) return "ComplexFurniture";
            if (n.Contains("Robotic")) return "MicroelectronicsBasics";
            if (n.Contains("Cyber") && !n.StartsWith("HBG2_Cheat")) return "Fabrication";
            return null;
        }

        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.ResearchMode, HBG2Settings.HideVanillaBed);
            var beds = HBG2Core.BedDefs.Where(d => Expected(d) != null).ToList();
            var cheat = HBG2Core.BedDefs.Where(d => Expected(d) == null).ToList();
            try
            {
                t.Check(beds.Count == 12, "twelve gated beds (" + beds.Count + "), " + cheat.Count + " cheat beds without a gate");
                t.Check(T.K.Info != null && T.K.Template.Get(HBG2Settings.ResearchMode) < 0.5f, "the research setting exists, default TechLevel");
                T.K.Set(HBG2Settings.ResearchMode, (float)(int)KitResearchMode.TechLevel); KitResearch.Apply(T.K);
                t.Check(KitResearch.ColonyLevel >= TechLevel.Industrial, "Industrial colony (" + KitResearch.ColonyLevel + ")");
                t.Check(beds.All(d => d.researchPrerequisites.NullOrEmpty() && d.IsResearchFinished), "default: all 12 beds are open without research: " + string.Join(", ", beds.Where(d => !d.researchPrerequisites.NullOrEmpty()).Select(d => d.defName)));
                t.Check(cheat.All(d => d.researchPrerequisites.NullOrEmpty()), "cheat beds never had a gate");
                var vanilla = DefDatabase<ThingDef>.GetNamedSilentFail("HospitalBed");
                t.Check(vanilla == null || !vanilla.researchPrerequisites.NullOrEmpty(), "the vanilla hospital bed is not ours and keeps its project");

                // presets and difficulty do not move it
                foreach (var id in new[] { "gentle", "strong", "standard" }) { T.K.ApplyPreset(id); KitResearch.Apply(T.K); }
                t.Check(KitResearch.Mode(T.K) == KitResearchMode.TechLevel && beds.All(d => d.researchPrerequisites.NullOrEmpty()), "the three presets leave the research mode alone");
                T.K.Set(HBG2Settings.ResearchMode, (float)(int)KitResearchMode.Research); KitResearch.Apply(T.K);
                foreach (var id in new[] { "gentle", "strong", "standard" }) { T.K.ApplyPreset(id); KitResearch.Apply(T.K); }
                t.Check(KitResearch.Mode(T.K) == KitResearchMode.Research, "and neither do they bring it back from Research mode");

                // Research mode: the original prerequisites
                var wrong = beds.Where(d => d.researchPrerequisites == null || d.researchPrerequisites.Count != 1 || d.researchPrerequisites[0].defName != Expected(d)).Select(d => d.defName).ToList();
                t.Check(wrong.Count == 0, "Research mode: each bed has its vanilla project again (ComplexFurniture / MicroelectronicsBasics / Fabrication)" + (wrong.Count > 0 ? ": wrong " + string.Join(", ", wrong) : ""));
                var unfinished = beds.Where(d => !d.IsResearchFinished).ToList();
                t.Check(unfinished.Count > 0, "Research mode: beds whose project is unfinished are locked (" + unfinished.Count + " of 12)");
                t.Check(cheat.All(d => d.researchPrerequisites.NullOrEmpty()), "Research mode: cheat beds still have none");

                // the vanilla project's note belongs to another edit group and survives both modes
                var proj = DefDatabase<ResearchProjectDef>.GetNamed("HospitalBed");
                string note = "HBG2.ResearchNote".Translate().ToString();
                T.Set(HBG2Settings.HideVanillaBed, true);
                T.K.Set(HBG2Settings.ResearchMode, (float)(int)KitResearchMode.TechLevel); KitResearch.Apply(T.K);
                t.Check(proj.description.EndsWith(note), "TechLevel: the note on the vanilla project is still there");
                T.K.Set(HBG2Settings.ResearchMode, (float)(int)KitResearchMode.Research); KitResearch.Apply(T.K);
                t.Check(proj.description.EndsWith(note) && beds.All(d => !d.researchPrerequisites.NullOrEmpty()), "Research: note still there, gate back");

                // ten toggles end where they started
                for (int i = 0; i < 10; i++) { T.K.Set(HBG2Settings.ResearchMode, (float)(int)(i % 2 == 0 ? KitResearchMode.TechLevel : KitResearchMode.Research)); KitResearch.Apply(T.K); }
                t.Check(beds.All(d => !d.researchPrerequisites.NullOrEmpty()), "ten toggles later (ended in Research): gate intact");
                T.K.Set(HBG2Settings.ResearchMode, (float)(int)KitResearchMode.TechLevel); KitResearch.Apply(T.K);
                t.Check(beds.All(d => d.researchPrerequisites.NullOrEmpty()), "and open again in TechLevel");
                // the bed is really buildable in the build menu logic: the vanilla check the designator uses
                t.Check(beds.All(d => d.IsResearchFinished), "IsResearchFinished (the designator's test) is true for every bed");
            }
            finally { }
            keep.Restore();
            KitResearch.Apply(T.K);
            yield return 1;
        }
    }

    // 16: a map without Gen 2 beds pays nothing; with one, the scan runs.
    sealed class PerfSuite : KitTestSuite
    {
        public override string Name => "hbg2.perf";
        public override IEnumerable<int> Run(TestContext t)
        {
            T.ClearAllBeds(t.Map);
            int s0 = HBG2HealScan.ScansWithBeds;
            yield return 1200;
            t.Check(!HBG2Core.MapHasGen2Bed(t.Map) && HBG2HealScan.ScansWithBeds == s0, "no Gen 2 bed: the scan returns at once (" + (HBG2HealScan.ScansWithBeds - s0) + " full scans)");
            var bed = T.SpawnBed(t, T.Def("HBG2_AnimalHerbal"), ThingDefOf.WoodLog);
            yield return 600;
            t.Check(HBG2HealScan.ScansWithBeds > s0, "with a bed the scan runs (" + (HBG2HealScan.ScansWithBeds - s0) + ")");
            T.Clean(bed);
        }
    }

    // 17: infection clearing, permanent cure on/off, Luciferium cooperation; healing section off = vanilla.
    sealed class HealSuite : KitTestSuite
    {
        public override string Name => "hbg2.heal";
        public override string Section => HBG2Settings.Healing;
        public override int MaxTicks => 20000;
        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.HealPermanent, HBG2Settings.CooperateLuci, HBG2Settings.WoundKey(0));
            var gen2 = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), ThingDefOf.WoodLog);
            var vanilla = T.SpawnBed(t, T.Def("HospitalBed"), null);
            if (gen2 == null || vanilla == null) yield break;
            var anest = T.Hd("Anesthetic");

            // infections: one patient per bed, same start
            var pi = T.NewPatient(t); var pv = T.NewPatient(t);
            foreach (var p in new[] { pi, pv }) { T.Add(p, anest, 1f); T.Add(p, HediffDefOf.WoundInfection, 0.5f, T.Torso(p)); }
            T.Tuck(pi, gen2); T.Tuck(pv, vanilla);
            yield return 2000;
            float si = pi.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.WoundInfection)?.Severity ?? 0f;
            float sv = pv.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.WoundInfection)?.Severity ?? 0f;
            t.Check(si < sv - 0.02f, "wound infection falls faster in the Gen 2 bed (" + si.ToString("0.000") + " vs vanilla " + sv.ToString("0.000") + ")");
            T.Clean(pv);

            // permanent cure
            var scarDef = HediffDefOf.Cut;
            var scar = T.Add(pi, scarDef, 4f, T.Torso(pi));
            var gp = scar.TryGetComp<HediffComp_GetsPermanent>();
            if (gp != null) gp.IsPermanent = true;
            t.Check(scar.IsPermanent(), "the test scar is permanent");
            T.Set(HBG2Settings.WoundKey(0), 30f);
            T.Set(HBG2Settings.HealPermanent, false);
            float s0 = scar.Severity;
            yield return 1600;
            t.Check(!scar.ShouldRemove && Mathf.Approximately(scar.Severity, s0), "scar cure off: the scar stays");
            T.Set(HBG2Settings.HealPermanent, true);
            T.Set(HBG2Settings.CooperateLuci, true);
            var luci = T.Add(pi, T.Hd("LuciferiumHigh"), 1f);
            yield return 1600;
            t.Check(pi.health.hediffSet.hediffs.Contains(scar) && Mathf.Abs(scar.Severity - s0) < 0.01f, "on Luciferium with cooperation: the bed leaves the scar to the drug");
            T.Set(HBG2Settings.CooperateLuci, false);
            yield return 1600;
            t.Check(!pi.health.hediffSet.hediffs.Contains(scar) || scar.Severity < s0 - 0.1f, "cooperation off: the bed cures the scar (" + (pi.health.hediffSet.hediffs.Contains(scar) ? scar.Severity.ToString("0.00") : "gone") + ")");
            if (luci != null && pi.health.hediffSet.hediffs.Contains(luci)) pi.health.RemoveHediff(luci);

            // healing off: factor 1 and stats like the vanilla hospital bed
            K().Current.SetSection(HBG2Settings.Healing, false); DefMutator.ApplyAll();
            var imm = DefDatabase<StatDef>.GetNamed("ImmunityGainSpeedFactor");
            float vImm = T.Def("HospitalBed").statBases.FirstOrDefault(s => s.stat == imm)?.value ?? imm.defaultBaseValue;
            t.Check(HBG2Core.WoundFactor(gen2) == 1f && Mathf.Approximately(gen2.def.statBases.First(s => s.stat == imm).value, vImm), "Healing off: wound factor 1, immunity like the vanilla bed (" + vImm + ")");
            K().Current.SetSection(HBG2Settings.Healing, true); DefMutator.ApplyAll();
            t.Check(Mathf.Approximately(gen2.def.statBases.First(s => s.stat == imm).value, HBG2Features.Immunity(0)), "Healing on again: immunity from the setting");
            T.Clean(pi, gen2, vanilla);
            keep.Restore();
            yield return 1;
        }
        static KitMod K() => T.K;
    }

    // 2.1: the shared classifier in the bed. A patient with gut worms, muscle parasites, plague and mechanites is cured; anaesthesia and
    // an addiction are not touched; the Luciferium cooperation rule does not stop it; the settings are real switches.
    sealed class HealingConditionsSuite : KitTestSuite
    {
        public override string Name => "hbg2.healing";
        public override string Section => HBG2Settings.Healing;
        public override int MaxTicks => 20000;

        static bool Has(Pawn p, HediffDef d) => d != null && p.health.hediffSet.hediffs.Any(h => h.def == d);

        // Runs the heal scan directly (the bed factor, not wall-clock, decides how many are needed); the patient must stay in the bed.
        static void Scans(TestContext t, Pawn p, Building_Bed bed, int n)
        {
            for (int i = 0; i < n && p.CurrentBed() == bed; i++) HBG2HealScan.Scan(t.Map);
        }

        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.HealPermanent, HBG2Settings.CooperateLuci, HBG2Settings.CureParasites, HBG2Settings.CureDiseases, HBG2Settings.CureModded);
            var gen2 = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), ThingDefOf.WoodLog);
            if (gen2 == null) yield break;

            HediffDef worms = T.Hd("GutWorms"), muscle = T.Hd("MuscleParasites"), plague = T.Hd("Plague"), mech = T.Hd("FibrousMechanites"), anest = T.Hd("Anesthetic");
            t.Check(worms != null && muscle != null && plague != null && mech != null && anest != null, "the vanilla defs the suite needs exist");
            t.Check(KitHealth.Kind(worms) == KitHealKind.Parasite && KitHealth.Kind(muscle) == KitHealKind.Parasite, "gut worms and muscle parasites are Parasites for the shared classifier");
            t.Check(KitHealth.Kind(anest) == KitHealKind.None, "anaesthesia is not a condition for the classifier");

            var p = T.NewPatient(t);
            T.Add(p, anest, 1f);
            var sick = new[] { T.Add(p, worms, 0.001f), T.Add(p, muscle, 0.001f), T.Add(p, plague, 0.4f), T.Add(p, mech, 0.4f) };
            T.Set(HBG2Settings.HealPermanent, true);
            T.Set(HBG2Settings.CooperateLuci, true);   // the cooperation rule must not shelter these
            var luci = T.Hd("LuciferiumHigh") != null ? T.Add(p, T.Hd("LuciferiumHigh"), 1f) : null;
            T.Tuck(p, gen2);
            yield return 120;
            if (p.CurrentBed() != gen2) { t.Check(false, "the patient lies in the Gen 2 bed: " + T.WhyNotInBed(p, gen2)); T.Clean(p, gen2); keep.Restore(); yield break; }
            t.Check(HBG2Core.ExternalPermanentHealerActive(p) == (luci != null), "the cooperation signal is active on Luciferium (so the old rule would have deferred)");

            // negative control: both switches off, nothing of this is cured
            T.Set(HBG2Settings.CureParasites, false);
            T.Set(HBG2Settings.CureDiseases, false);
            Scans(t, p, gen2, 400);
            t.Check(Has(p, worms) && Has(p, muscle) && Has(p, plague) && Has(p, mech), "switches off: worms, parasites, plague and mechanites stay");

            // parasites only (illness switch still off)
            T.Set(HBG2Settings.CureParasites, true);
            Scans(t, p, gen2, 1500);
            t.Check(!Has(p, worms) && !Has(p, muscle), "gut worms and muscle parasites are cured in the Gen 2 bed (chance per scan)");
            t.Check(Has(p, plague) && Has(p, mech), "illnesses stay while their switch is off");

            // illnesses outright (Luciferium edition on)
            T.Set(HBG2Settings.CureDiseases, true);
            Scans(t, p, gen2, 400);
            t.Check(!Has(p, plague) && !Has(p, mech), "plague and mechanites are cured outright with the Luciferium edition on, also under Luciferium");

            // untouched: anaesthesia and the drug itself
            t.Check(Has(p, anest), "anaesthesia is untouched");
            if (luci != null) t.Check(Has(p, luci.def), "the Luciferium high itself is untouched");

            // a plain bed (Luciferium edition off): parasites still go, illnesses stay to the immunity stat
            T.Set(HBG2Settings.HealPermanent, false);
            var w2 = T.Add(p, worms, 0.001f); var pl2 = T.Add(p, plague, 0.4f);
            Scans(t, p, gen2, 1500);
            t.Check(!Has(p, worms), "worms are cured without the Luciferium edition too");
            t.Check(Has(p, plague), "plague is left to the immunity stat without the Luciferium edition");
            t.Check(Has(p, anest), "anaesthesia still untouched");

            T.Clean(p, gen2);
            keep.Restore();
            yield return 1;
        }
    }

    // Review fixes 29.11.2026 (F5, F8): a def the classifier never cures (KitHealInfo never) is neither drained nor removed by the
    // serious-condition drive even when a surgery recipe names it, and a tier that is not active (miracle bed, Cheats off and
    // "switched-off sections stop working") cures nothing extra, parasites included.
    sealed class HealingFixSuite : KitTestSuite
    {
        public override string Name => "hbg2.healfix";
        public override string Section => HBG2Settings.Healing;
        public override int MaxTicks => 20000;

        static bool Has(Pawn p, HediffDef d) => d != null && p.health.hediffSet.hediffs.Any(h => h.def == d);
        static void Scans(TestContext t, Pawn p, Building_Bed bed, int n) { for (int i = 0; i < n && p.CurrentBed() == bed; i++) HBG2HealScan.Scan(t.Map); }

        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.HealPermanent, HBG2Settings.CureParasites, HBG2Settings.CureDiseases, HBG2Settings.ShowCheats, HBG2Settings.CheatBed, HBG2Settings.OffStopsWorking);
            T.Set(HBG2Settings.HealPermanent, true); T.Set(HBG2Settings.CureParasites, true); T.Set(HBG2Settings.CureDiseases, true);

            // ---- F5: a "never" hediff that a surgery recipe would make serious-curable
            var never = new HediffDef { defName = "HBG2Test_NeverCure", label = "never cured", hediffClass = typeof(Hediff), isBad = true, modExtensions = new List<DefModExtension> { new KitHealInfo { never = true } } };
            t.Check(KitHealth.Kind(never) == KitHealKind.None, "the test def is kind None for the classifier (KitHealInfo never)");
            var gen2 = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), ThingDefOf.WoodLog);
            if (gen2 == null) { keep.Restore(); yield break; }
            var p = T.NewPatient(t);
            T.Add(p, T.Hd("Anesthetic"), 1f);   // keeps the patient down and in bed
            HBG2Core.SeriousCurableDefs.Add(never);
            Hediff mark = null;
            try
            {
                mark = T.Add(p, never, 0.05f);
                T.Tuck(p, gen2);
                yield return 120;
                if (p.CurrentBed() != gen2) { t.Check(false, "the patient lies in the Gen 2 bed: " + T.WhyNotInBed(p, gen2)); }
                else
                {
                    float before = mark.Severity;
                    Scans(t, p, gen2, 60);
                    t.Check(Has(p, never) && Mathf.Abs(mark.Severity - before) < 1e-6f, "a protected (never) hediff is neither drained nor removed by the serious-condition drive (severity " + before.ToString("0.000") + " -> " + mark.Severity.ToString("0.000") + ")");
                    p.health.RemoveHediff(mark);
                }
            }
            finally { HBG2Core.SeriousCurableDefs.Remove(never); }
            T.Clean(p, gen2);

            // ---- F8: miracle bed while its tier is inactive heals like a vanilla bed, also parasites; active it cures them
            var worms = T.Hd("GutWorms");
            var miracle = T.SpawnBed(t, T.Def("HBG2_CheatBed"), ThingDefOf.WoodLog);
            if (worms == null || miracle == null) { t.Check(false, "gut worms and a miracle bed exist"); T.Clean(miracle); keep.Restore(); yield break; }
            var q = T.NewPatient(t);
            T.Add(q, worms, 0.001f);
            T.Add(q, T.Hd("Anesthetic"), 1f);
            T.Set(HBG2Settings.ShowCheats, false); T.Set(HBG2Settings.OffStopsWorking, true);
            t.Check(!HBG2Features.TierActive(HBG2Core.IndexOf(miracle.def)), "the miracle tier is inactive (Cheats off, switched-off sections stop working)");
            T.Tuck(q, miracle);
            yield return 120;
            if (q.CurrentBed() != miracle) { t.Check(false, "the patient lies in the miracle bed: " + T.WhyNotInBed(q, miracle)); T.Clean(q, miracle); keep.Restore(); yield break; }
            Scans(t, q, miracle, 1500);
            t.Check(Has(q, worms), "inactive tier: gut worms stay (a vanilla bed does not cure them)");
            T.Set(HBG2Settings.OffStopsWorking, false);
            t.Check(HBG2Features.TierActive(HBG2Core.IndexOf(miracle.def)), "the miracle tier works again (a built bed keeps working)");
            Scans(t, q, miracle, 1500);
            t.Check(!Has(q, worms), "active tier: gut worms are cured");
            T.Clean(q, miracle);
            keep.Restore();
            yield return 1;
        }
    }

    // 30.11.2026: the scar cure no longer floods the message line. Ten scars cured in one burst: Never sends none, OneHourApart one
    // summary (the next burst inside the hour waits and goes out after the hour), Always one per scar.
    sealed class HealMessageSuite : KitTestSuite
    {
        public override string Name => "hbg2.healmsg";
        public override string Section => HBG2Settings.Healing;
        public override int MaxTicks => 6000;

        // Ten permanent scars (7 cuts, 3 bites) cured one by one through the real HealOne.
        static void Burst(TestContext t, Pawn p)
        {
            for (int i = 0; i < 10; i++)
            {
                var def = i < 7 ? HediffDefOf.Cut : HediffDefOf.Bite;
                var scar = T.Add(p, def, 0.1f, T.Torso(p));
                var gp = scar.TryGetComp<HediffComp_GetsPermanent>();
                if (gp != null) gp.IsPermanent = true;
                if (!scar.IsPermanent()) { t.Check(false, "the test scar " + i + " is permanent"); return; }
                HBG2HealScan.HealOne(p, scar);
                if (p.health.hediffSet.hediffs.Contains(scar)) { t.Check(false, "the scar " + i + " was cured in one event"); return; }
            }
        }

        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.HealMessages);
            var p = T.NewPatient(t);
            t.Check(PawnUtility.ShouldSendNotificationAbout(p), "the test patient is one the game announces things about");
            t.Check(HBG2HealMessages.Mode == HBG2HealMessageMode.OneHourApart, "the default is one summary per hour");

            // Never
            T.Set(HBG2Settings.HealMessages, (float)(int)HBG2HealMessageMode.Never);
            HBG2HealMessages.Reset();
            int s0 = HBG2HealMessages.Sent;
            Burst(t, p);
            t.Check(HBG2HealMessages.Sent == s0, "Never: ten scars cured, " + (HBG2HealMessages.Sent - s0) + " messages");

            // OneHourApart
            T.Set(HBG2Settings.HealMessages, (float)(int)HBG2HealMessageMode.OneHourApart);
            HBG2HealMessages.Reset();
            s0 = HBG2HealMessages.Sent;
            Burst(t, p);
            t.Check(HBG2HealMessages.Sent == s0, "OneHourApart: nothing goes out before the next scan, so the burst lands in one line");
            HBG2HealMessages.FlushDue(Find.TickManager.TicksGame);
            t.Check(HBG2HealMessages.Sent == s0 + 1, "OneHourApart: ten scars cured, " + (HBG2HealMessages.Sent - s0) + " message (want 1)");
            string txt = HBG2HealMessages.LastText ?? "";
            t.Check(txt.Contains("x7") && txt.Contains("x3") && txt.Contains(p.LabelShort), "the summary names the pawn and counts per kind: \"" + txt + "\"");
            Burst(t, p);
            t.Check(HBG2HealMessages.Sent == s0 + 1, "a second burst inside the hour waits: still " + (HBG2HealMessages.Sent - s0) + " message");
            HBG2HealMessages.FlushDue(Find.TickManager.TicksGame + 600);
            t.Check(HBG2HealMessages.Sent == s0 + 1, "a scan 600 ticks later still sends nothing");
            HBG2HealMessages.FlushDue(Find.TickManager.TicksGame + HBG2HealMessages.HourTicks + 10);
            t.Check(HBG2HealMessages.Sent == s0 + 2, "after the hour the waiting cures go out as one more message: " + (HBG2HealMessages.Sent - s0));
            HBG2HealMessages.FlushDue(Find.TickManager.TicksGame + 3 * HBG2HealMessages.HourTicks);
            t.Check(HBG2HealMessages.Sent == s0 + 2, "nothing waiting: nothing more is sent");
            var q = T.NewPatient(t);
            Burst(t, q);
            HBG2HealMessages.FlushDue(Find.TickManager.TicksGame + 3 * HBG2HealMessages.HourTicks);
            t.Check(HBG2HealMessages.Sent == s0 + 3, "another colonist has their own hour: one message for them");

            // Always
            T.Set(HBG2Settings.HealMessages, (float)(int)HBG2HealMessageMode.Always);
            HBG2HealMessages.Reset();
            s0 = HBG2HealMessages.Sent;
            Burst(t, p);
            t.Check(HBG2HealMessages.Sent == s0 + 10, "Always: ten scars cured, " + (HBG2HealMessages.Sent - s0) + " messages (want 10)");

            T.Clean(p, q);
            keep.Restore();
            HBG2HealMessages.Reset();
            yield return 1;
        }
    }

    // Review finding 14: the heal scan is fenced. It provokes one error on purpose, marked as expected for the harness, kit.smoke and
    // jbmod's probe (part of `test all` again since framework pass 3).
    sealed class FenceSuite : KitTestSuite
    {
        public override string Name => "hbg2.fence";
        public override string Section => HBG2Settings.Healing;
        public override IEnumerable<int> Run(TestContext t)
        {
            var bed = T.SpawnBed(t, T.Def("HBG2_BedHerbal"), ThingDefOf.WoodLog);
            if (bed == null) yield break;
            yield return 1;
            int mark = t.Mark();
            t.ExpectRedError("heal scan fence test");
            int scans = HBG2HealScan.ScansWithBeds;
            HBG2HealScan.testThrowOnce = true;
            bool escaped = false;
            try { HBG2HealScan.Scan(t.Map); } catch { escaped = true; }
            t.Check(!escaped && !HBG2HealScan.testThrowOnce, "an exception inside the heal scan does not escape the tick");
            escaped = false;
            try { HBG2HealScan.Scan(t.Map); } catch { escaped = true; }
            t.Check(!escaped && HBG2HealScan.ScansWithBeds == scans + 2 && !T.K.IsPaused(HBG2Settings.Healing), "the next scan runs normally; one error does not pause Healing");
            t.CheckNoRedErrors(mark, "no red error besides the provoked, expected one");
            T.Clean(bed);
        }
    }

    // Cheats: hidden until unlocked, costs and skill applied and restored exactly.
    sealed class CheatsSuite : KitTestSuite
    {
        public override string Name => "hbg2.cheats";
        public override string Section => HBG2Settings.Cheats;
        public override IEnumerable<int> Run(TestContext t)
        {
            var keep = new T.Keep(HBG2Settings.ShowCheats, HBG2Settings.CostOneResource, HBG2Settings.SkillToOne, HBG2Settings.CostNormalBed);
            var k = T.K;
            var def = T.Def("HBG2_BedCyber");
            int skill0 = def.constructionSkillPrerequisite, stuff0 = def.costStuffCount, list0 = def.costList?.Count ?? 0;
            var frame = DefDatabase<ThingDef>.AllDefs.FirstOrDefault(d => d.entityDefToBuild == def && d.IsFrame);
            T.Set(HBG2Settings.ShowCheats, false);
            string why = k.WhyOff(HBG2Settings.Cheats);
            t.Check(!k.On(HBG2Settings.Cheats) && !string.IsNullOrEmpty(why), "Cheats hidden until unlocked (section unavailable: " + why + ")");
            T.Set(HBG2Settings.ShowCheats, true);
            t.Check(k.On(HBG2Settings.Cheats), "unlocked: the Cheats section is on");
            T.Set(HBG2Settings.CostOneResource, true); T.Set(HBG2Settings.SkillToOne, true);
            t.Check(def.costList == null && def.costStuffCount == 1, "one-resource cost applied");
            t.Check(def.constructionSkillPrerequisite == 1 && (frame == null || frame.constructionSkillPrerequisite == 1), "skill 1 applied to the bed and its frame");
            T.Set(HBG2Settings.CostOneResource, false); T.Set(HBG2Settings.CostNormalBed, true);
            t.Check(def.costStuffCount == T.Def("Bed").costStuffCount, "vanilla-bed cost applied");
            T.Set(HBG2Settings.ShowCheats, false);
            t.Check(def.constructionSkillPrerequisite == skill0 && def.costStuffCount == stuff0 && (def.costList?.Count ?? 0) == list0 && (frame == null || frame.constructionSkillPrerequisite == skill0),
                "hidden again: skill " + def.constructionSkillPrerequisite + " and costs back to the originals");
            keep.Restore();
            yield return 1;
        }
    }

    // 19: with RimWard (explicit run with RimWard as an extra mod).
    sealed class RimWardSuite : KitTestSuite
    {
        public override string Name => "hbg2.rimward";
        public override bool ExplicitOnly => true;
        public override IEnumerable<int> Run(TestContext t)
        {
            t.Check(T.RimWardLoaded, "RimWard is active (KitDetect, local extra mod in a jbmod slot)");
            var def = T.Def("HBG2_BedHerbal");
            int n = def.comps.Count(c => c.GetType().Name == "CompProperties_HospitalBed");
            t.Check(n == 1, "RimWard's hospital-bed comp is on Gen 2 beds exactly once (" + n + ")");
            var bed = T.SpawnBed(t, def, ThingDefOf.WoodLog);
            if (bed == null) yield break;
            yield return 1;
            t.Check(bed.GetComp<CompHBG2Info>().CompGetGizmosExtra().Count() == 0, "Hospital Beds Gen 2 draws no bed button of its own");
            var gizmos = bed.GetGizmos().OfType<Command>().Select(g => g.defaultLabel ?? "").ToList();
            int hosp = gizmos.Count(g => g == "CommandBedSetAsHospitalLabel".Translate().ToString());
            t.Check(hosp <= 1, "at most one RimWard hospital toggle (" + hosp + "): " + string.Join(", ", gizmos.Take(12)));
            t.Check(HBG2SaveData.UseButtonShown == KitHearth.HearthHarbor, "letter names the Use button only together with Hearth & Harbor");
            t.Check(bed.Medical == true && (bed.GetComp<CompHBG2Info>().CompInspectStringExtra() ?? "").Contains("HBG2.Inspect.ModeMedical".Translate().ToString()), "our mode line agrees with the bed (ward)");
            T.Clean(bed);
        }
    }

    // Save round trip with every Gen 2 bed (jbmod saveload <label> --build hbg2.saveprep --load hbg2.savecheck). Phase 1 places all 14 beds
    // in every mode a player uses (ward, personal with owner, prisoner, slave), one more minified bed on the ground and one in a colonist's
    // inventory, and writes a digest next to the run's output; kit.saveload saves after it. Phase 2 compares the digest, checks the
    // first-bed flag, that the save names no class of this mod, and reinstalls both minified beds.
    static class SaveDigest
    {
        internal static string File()
        {
            string o = Environment.GetEnvironmentVariable("JB_TEST_OUT");
            string dir = string.IsNullOrEmpty(o) ? null : System.IO.Path.GetDirectoryName(o);
            return System.IO.Path.Combine(string.IsNullOrEmpty(dir) ? GenFilePaths.ConfigFolderPath : dir, "hbg2_save_digest.txt");
        }

        static string Line(Building_Bed b, string where) => string.Join(" ", where, b.ThingID, b.Stuff?.defName ?? "-", b.Spawned ? b.Position.ToString() : "-",
            b.Spawned ? b.Rotation.ToString() : "-", "medical=" + b.Medical, "type=" + b.ForOwnerType,
            "owners=" + string.Join(",", b.OwnersForReading.Select(p => p.ThingID)), "faction=" + b.Faction?.def?.defName,
            "quality=" + (b.TryGetComp<CompQuality>()?.Quality.ToString() ?? "-"));

        internal static IEnumerable<(Building_Bed bed, string where, Thing holder)> Beds(Map map)
        {
            foreach (var b in map.listerThings.AllThings.OfType<Building_Bed>().Where(b => HBG2Core.IsGen2Bed(b.def)).OrderBy(b => b.thingIDNumber))
                yield return (b, "placed", null);
            foreach (var m in map.listerThings.ThingsInGroup(ThingRequestGroup.MinifiedThing).OfType<MinifiedThing>().OrderBy(m => m.thingIDNumber))
                if (m.InnerThing is Building_Bed b && HBG2Core.IsGen2Bed(b.def)) yield return (b, "minified-ground", m);
            foreach (var p in map.mapPawns.FreeColonists.OrderBy(p => p.thingIDNumber))
                foreach (var m in p.inventory.innerContainer.OfType<MinifiedThing>())
                    if (m.InnerThing is Building_Bed b && HBG2Core.IsGen2Bed(b.def)) yield return (b, "minified-inventory", m);
        }

        internal static string Of(Map map) => string.Join("\n", Beds(map).Select(x => Line(x.bed, x.where)));
    }

    sealed class SavePrepSuite : KitTestSuite
    {
        public override string Name => "hbg2.saveprep";
        public override bool ExplicitOnly => true;
        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            T.ClearAllBeds(map);
            var cols = map.mapPawns.FreeColonists.ToList();
            int k = 0, o = 0;
            foreach (var d in HBG2Core.BedDefs)
            {
                if (!TestCells.TryFindFreeRect(map, 4, 4, out var r)) { t.Check(false, "room for " + d.defName); yield break; }
                var th = ThingMaker.MakeThing(d, d.MadeFromStuff ? (d.stuffCategories.Contains(StuffCategoryDefOf.Woody) ? ThingDefOf.WoodLog : ThingDefOf.Steel) : null);
                th.TryGetComp<CompQuality>()?.SetQuality((QualityCategory)(k % 7), ArtGenerationContext.Colony);
                th.SetFaction(Faction.OfPlayer);
                var b = (Building_Bed)GenSpawn.Spawn(th, r.CenterCell, map, Rot4.North);
                int role = k++ % 4;
                if (!b.def.building.bed_humanlike) b.Medical = role % 2 == 0;
                else if (role == 0) b.Medical = true;
                else if (role == 1) { b.Medical = false; if (o < cols.Count) b.CompAssignableToPawn.TryAssignPawn(cols[o++]); }
                else if (role == 2) { b.Medical = false; b.ForOwnerType = BedOwnerType.Prisoner; }
                else { b.Medical = false; if (ModsConfig.IdeologyActive) b.ForOwnerType = BedOwnerType.Slave; }
            }
            yield return 1;
            // two more beds, minified: a personal one on the ground, a ward bed in a colonist's inventory
            var single = T.Def("HBG2_BedRobotic");
            foreach (bool inInventory in new[] { false, true })
            {
                var b = T.SpawnBed(t, single, ThingDefOf.Steel, QualityCategory.Excellent);
                if (b == null) yield break;
                b.Medical = inInventory;
                var mini = b.MakeMinified();
                if (inInventory && cols.Count > 0) t.Check(cols[0].inventory.innerContainer.TryAdd(mini), "a minified ward bed goes into " + cols[0].LabelShort + "'s inventory");
                else
                {
                    t.Check(T.FindSpot(map, 3, 3, out var spot), "room for a minified bed on the ground");
                    GenSpawn.Spawn(mini, spot.CenterCell, map);
                }
            }
            yield return 1;
            int n = SaveDigest.Beds(map).Count();
            t.Check(n == HBG2Core.BedDefs.Count + 2, "beds before saving: " + n + " (" + HBG2Core.BedDefs.Count + " placed, 2 minified)");
            t.Check(HBG2SaveData.firstBedLetterShown, "the first-bed flag is set before saving");
            System.IO.File.WriteAllText(SaveDigest.File(), SaveDigest.Of(map));
            t.Note("digest written: " + SaveDigest.File());
        }
    }

    sealed class SaveCheckSuite : KitTestSuite
    {
        public override string Name => "hbg2.savecheck";
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;
        public override int MaxTicks => 6000;
        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            t.Check(t.Phase == 2, "a game loaded from a save (" + t.LoadedSave + ")");
            string file = SaveDigest.File();
            string want = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : null;
            string got = SaveDigest.Of(map);
            t.Check(want != null, "digest from before the save exists");
            if (want != null)
            {
                var w = want.Split('\n'); var g = got.Split('\n');
                foreach (var l in w.Except(g).Take(8)) t.Note("before: " + l);
                foreach (var l in g.Except(w).Take(8)) t.Note("after:  " + l);
                t.Check(want == got, "bed digest after the load matches: " + g.Length + " beds (def, stuff, place, rotation, mode, owner type, owners, faction, quality; 2 minified)");
            }
            t.Check(HBG2SaveData.firstBedLetterShown, "the first-bed flag came back with the save");

            string path = t.LoadedSave == null ? null : GenFilePaths.FilePathForSavedGame(t.LoadedSave);
            string text = path != null && System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : null;
            if (text != null)
            {
                var classes = System.Text.RegularExpressions.Regex.Matches(text, "HospitalBedsGen2\\.[A-Za-z0-9_]+").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).Distinct().ToList();
                t.Check(classes.Count == 0, "the save names no class of this mod" + (classes.Count > 0 ? " (" + string.Join(", ", classes) + ")" : ""));
                t.Check(map.components.All(c => !(c is HBG2_HealMapComponent)), "no legacy heal component in the running map");
            }
            else t.Note("save file not found next to the loaded game (" + path + "): class check skipped");

            // the minified beds go back into the world: the mode they had is kept (ward stays ward, personal stays personal)
            int mark = t.Mark();
            foreach (var x in SaveDigest.Beds(map).Where(x => x.holder != null).ToList())
            {
                bool was = x.bed.Medical;
                var mini = (MinifiedThing)x.holder;
                if (mini.ParentHolder is Pawn_InventoryTracker inv) inv.innerContainer.Remove(mini);
                else if (mini.Spawned) mini.DeSpawn();
                var inner = mini.InnerThing; mini.InnerThing = null; mini.Destroy();
                if (!T.FindSpot(map, 4, 4, out var spot)) { t.Check(false, "room to reinstall"); yield break; }
                var back = GenSpawn.Spawn(inner, spot.CenterCell, map, Rot4.North) as Building_Bed;
                yield return 1;
                t.Check(back != null && back.Medical == was, x.where + " bed reinstalled after the load keeps its mode (" + (was ? "ward" : "personal") + ")");
            }
            yield return 600;
            t.CheckNoRedErrors(mark, "reinstalling and 600 ticks with every bed: no red error of ours");
        }
    }

    // An OLD save loaded into this build (a 1.x save with the old map component in every map, or a save of the 2.0 head before the
    // framework's MapData): beds come back, the legacy component is dropped, a save made now names no class of this mod. When the old run
    // left its with-beds digest (label hbg2_withbeds…, digest format of that head), the beds are compared field for field.
    sealed class OldSaveSuite : KitTestSuite
    {
        public override string Name => "hbg2.oldsave";
        public override bool ExplicitOnly => true;
        public override bool KeepsLoadedGame => true;
        public override int MaxTicks => 8000;
        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            int mark = t.Mark();
            t.Check(t.Phase == 2, "a game loaded from an old save (" + t.LoadedSave + ")");
            var beds = map.listerBuildings.allBuildingsColonist.OfType<Building_Bed>().Where(b => HBG2Core.IsGen2Bed(b.def)).OrderBy(b => b.thingIDNumber).ToList();
            t.Check(beds.Count > 0, "Gen 2 beds came back: " + beds.Count);
            string dir = System.IO.Path.GetDirectoryName(Environment.GetEnvironmentVariable("JB_TEST_OUT") ?? "") ?? "";
            string digestFile = System.IO.Path.Combine(dir, "hbg2_withbeds_digest.txt");
            if (System.IO.File.Exists(digestFile))
            {
                string want = System.IO.File.ReadAllText(digestFile);
                string got = string.Join("\n", beds.Select(b => string.Join(" ", b.ThingID, b.Stuff?.defName ?? "-", b.Position.ToString(), b.Rotation.ToString(),
                    "medical=" + b.Medical, "type=" + b.ForOwnerType, "owners=" + string.Join(",", b.OwnersForReading.Select(p => p.ThingID)), "faction=" + b.Faction?.def?.defName)));
                var w = want.Split('\n'); var g = got.Split('\n');
                foreach (var l in w.Except(g).Take(8)) t.Note("before: " + l);
                foreach (var l in g.Except(w).Take(8)) t.Note("after:  " + l);
                t.Check(want == got, "beds equal the old build's digest field for field (" + g.Length + ": def, stuff, place, rotation, mode, owner type, owners, faction)");
                t.Check(HBG2SaveData.firstBedLetterShown, "the first-bed flag of the old save came back (framework SaveData)");
            }
            else t.Note("no digest of the old run (" + digestFile + "): beds counted only");
            yield return 3;
            t.Check(Find.Maps.All(m => m.components.All(c => !(c is HBG2_HealMapComponent))), "the legacy heal component was dropped after the load");
            yield return 600;
            t.Check(HBG2HealScan.ScansWithBeds > 0, "the heal scan runs on the loaded map (" + HBG2HealScan.ScansWithBeds + " scans with beds)");
            t.Check(t.SaveGame("hbg2_resaved"), "saved again as hbg2_resaved");
            string path = GenFilePaths.FilePathForSavedGame("hbg2_resaved");
            string text = System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : "";
            var classes = System.Text.RegularExpressions.Regex.Matches(text, "HospitalBedsGen2\\.[A-Za-z0-9_]+").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).Distinct().ToList();
            t.Check(text.Length > 0 && classes.Count == 0, "the new save names no class of this mod" + (classes.Count > 0 ? " (" + string.Join(", ", classes) + ")" : ""));
            yield return 1800;
            t.CheckNoRedErrors(mark, "old save loaded and played 2400 ticks: no red error of ours");
        }
    }

    // "Prepare for removal" (Beds section) after hbg2.saveprep: every Gen 2 bed leaves the save, placed ones refund their materials.
    // jbmod HospitalBedsGen2 removal hbg2_prepared --build hbg2.saveprep,hbg2.prepremoval
    sealed class PrepRemovalSuite : KitTestSuite
    {
        public override string Name => "hbg2.prepremoval";
        public override bool ExplicitOnly => true;
        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            int before = SaveDigest.Beds(map).Count();
            int wood0 = map.listerThings.ThingsOfDef(ThingDefOf.WoodLog).Sum(x => x.stackCount);
            int mark = t.Mark();
            // a caravan on the world map with a packed Gen 2 bed in its cargo (the framework's held-things pass covers caravans since
            // pass 3; HBG2's own workaround is gone): one colonist leaves the map with it and comes back after the step
            Caravan caravan = null;
            var walker = map.mapPawns.FreeColonists.Skip(1).FirstOrDefault();
            if (walker != null)
            {
                var b = T.SpawnBed(t, T.Def("HBG2_BedCyber"), ThingDefOf.Steel);
                if (b == null) yield break;
                var mini = b.MakeMinified();
                caravan = CaravanMaker.MakeCaravan(new[] { walker }, Faction.OfPlayer, map.Tile, true);
                CaravanInventoryUtility.GiveThing(caravan, mini);
                var cargo = new List<Thing>(); ThingOwnerUtility.GetAllThingsRecursively(caravan, cargo, true);
                t.Check(cargo.OfType<MinifiedThing>().Any(m => m.InnerThing != null && HBG2Core.IsGen2Bed(m.InnerThing.def)), "a caravan (" + walker.LabelShort + ") carries a packed Gen 2 bed");
                before++;
            }
            else t.Note("only one colonist: no caravan case");
            yield return 1;
            var report = T.K.PrepareRemoval(HBG2Settings.Beds) ?? new List<string>();
            foreach (var l in report) t.Note("report: " + l);
            yield return 2;
            if (caravan != null)
            {
                var cargo = new List<Thing>(); ThingOwnerUtility.GetAllThingsRecursively(caravan, cargo, true);
                int ours = cargo.Count(x => !x.Destroyed && (HBG2Core.IsGen2Bed(x.def) || (x is MinifiedThing m && m.InnerThing != null && HBG2Core.IsGen2Bed(m.InnerThing.def))));
                int hollow = cargo.OfType<MinifiedThing>().Count(m => !m.Destroyed && m.InnerThing == null);
                t.Check(ours == 0 && hollow == 0, "the caravan's packed bed went as a whole (Gen 2 left " + ours + ", empty packages " + hollow + ")");
                CaravanEnterMapUtility.Enter(caravan, map, CaravanEnterMode.Edge, CaravanDropInventoryMode.DoNotDrop);
                yield return 1;
                t.Check(walker.Spawned && walker.Map == map, walker.LabelShort + " is back on the map");
            }
            int left = SaveDigest.Beds(map).Count() + map.listerThings.AllThings.Count(x => HBG2Core.IsGen2Bed(x.def) || HBG2Core.IsGen2Bed(x.def.entityDefToBuild as ThingDef));
            t.Check(before > 0 && left == 0, "prepare for removal: " + before + " beds before, " + left + " Gen 2 things left (placed, minified, in inventories, blueprints, frames)");
            t.Check(report.Count > 0, "the step wrote a report line");
            var heldAll = new List<Thing>(); ThingOwnerUtility.GetAllThingsRecursively(map, heldAll, true);
            int empty = heldAll.OfType<MinifiedThing>().Count(m => !m.Destroyed && m.InnerThing == null);
            t.Check(empty == 0, "no empty minified package left behind (" + empty + "): a packed bed in an inventory went as a whole");
            int wood1 = map.listerThings.ThingsOfDef(ThingDefOf.WoodLog).Sum(x => x.stackCount);
            t.Check(wood1 > wood0, "placed beds dropped their materials like a deconstruction (wood " + wood0 + " -> " + wood1 + ")");
            t.Check(map.mapPawns.FreeColonists.All(p => p.ownership?.OwnedBed == null || !HBG2Core.IsGen2Bed(p.ownership.OwnedBed.def)), "no colonist still owns a Gen 2 bed");
            yield return 300;
            t.CheckNoRedErrors(mark, "prepare for removal and 300 ticks: no red error of ours");
        }
    }
}
#endif
