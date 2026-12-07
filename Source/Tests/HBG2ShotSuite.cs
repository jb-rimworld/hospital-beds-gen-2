#if JB_TESTS
// hbg2.shots: Workshop gallery shots and a clip (explicit only). jbmod HospitalBedsGen2 test hbg2.shots <label> with JB_UI_SHOTS=1;
// pictures land in /private/tmp/claude-501/hh_tests/jb_shots_<label>/. Test code only, never shipped.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace HospitalBedsGen2.Tests
{
    sealed class ShotSuite : KitTestSuite
    {
        public override string Name => "hbg2.shots";
        public override bool ExplicitOnly => true;
        public override bool DrivenByFrames => true;
        public override int MaxFrames => 20000;

        static void Put(Building_Bed bed, Pawn p, System.Random rnd, int wounds)
        {
            Sh.Hurt(p, wounds, rnd);
            if (wounds != 3) Sh.Bandage(p);
            if (p.playerSettings != null) p.playerSettings.medCare = MedicalCareCategory.NoCare;
            T.Tuck(p, bed);
        }

        public override IEnumerable<int> Run(TestContext t)
        {
            var map = t.Map;
            var rnd = new System.Random(7);
            var made = new List<Thing>();
            Prefs.DevMode = false; Sh.NoTips = true; Sh.NoAlerts = true;
            // no research gate in the way, all three tiers buildable (the 2.2 default), the framework's welcome card out of the frame
            try { typeof(KitMod).Assembly.GetType("JBFramework.KitFirstStartCard")?.GetField("Suppressed", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(null, true); } catch { }
            foreach (int y in Sh.Wait(5)) yield return y;
            Sh.Noon(map); Sh.Pause();

            // ---- the ward: three tiers and a double, patients in all of them
            var floor = DefDatabase<TerrainDef>.GetNamedSilentFail("SterileTile") ?? TerrainDefOf.WoodPlankFloor;
            var wall = DefDatabase<ThingDef>.GetNamedSilentFail("BlocksMarble") ?? DefDatabase<ThingDef>.GetNamedSilentFail("BlocksSandstone") ?? ThingDefOf.WoodLog;
            t.Check(Sh.Room(map, 11, 5, floor, wall, out CellRect room, made), "a room for the ward");
            int x0 = room.minX, zb = room.minZ + 2;
            var beds = new List<Building_Bed>();
            ThingDef Def(string n) => T.Def(n);
            Building_Bed Bed(string def, int x, int z, ThingDef stuff = null) => (Building_Bed)Sh.Put(map, Def(def), new IntVec3(x, 0, z), Rot4.North, stuff ?? ThingDefOf.Steel, made);
            beds.Add(Bed("HBG2_BedHerbal", x0, zb, ThingDefOf.WoodLog));
            beds.Add(Bed("HBG2_BedRobotic", x0 + 3, zb, ThingDefOf.Steel));
            beds.Add(Bed("HBG2_BedCyber", x0 + 6, zb, ThingDefOf.Plasteel));
            beds.Add(Bed("HBG2_BedCyberDouble", x0 + 9, zb, ThingDefOf.Plasteel));
            t.Check(beds.All(b => b != null && b.Spawned), "four beds placed");
            // a few things that make it look lived in
            Sh.Put(map, DefDatabase<ThingDef>.GetNamedSilentFail("EndTable") ?? ThingDefOf.Door, new IntVec3(x0 + 1, 0, zb + 1), Rot4.North, ThingDefOf.WoodLog, made);
            if (DefDatabase<ThingDef>.GetNamedSilentFail("TorchLamp") is ThingDef torch) Sh.Put(map, torch, new IntVec3(room.minX, 0, room.maxZ), Rot4.North, null, made);
            if (DefDatabase<ThingDef>.GetNamedSilentFail("PlantPot") is ThingDef pot) Sh.Put(map, pot, new IntVec3(room.maxX, 0, room.maxZ), Rot4.North, null, made);
            var patients = new List<Pawn>();
            int[] wounds = { 3, 4, 3, 5, 4 };
            int k = 0;
            foreach (var b in beds)
            {
                int n = b.def.size.x == 2 ? 2 : 1;
                for (int s = 0; s < n; s++)
                {
                    var p = T.NewPatient(t);
                    patients.Add(p);
                    // Tuck uses the bed's own slot logic; a double takes two
                    Put(b, p, rnd, wounds[k++ % wounds.Length]);
                    foreach (int y in Sh.Wait(3)) yield return y;
                }
            }
            Sh.Speed(TimeSpeed.Fast);
            foreach (int y in Sh.Wait(160)) yield return y;
            Sh.Pause();
            foreach (int y in Sh.Wait(10)) yield return y;
            t.Note("in bed: " + patients.Count(p => p.InBed()) + " of " + patients.Count);
            // two colonists tend: one stands by the first bed, one by the last
            var docs = map.mapPawns.FreeColonistsSpawned.Where(p => !patients.Contains(p)).Take(2).ToList();
            Cam.Set(room.CenterCell, 4.9f, 0f, 0.2f);
            Sh.RemoveBlood(map, room.ExpandedBy(8));
            for (int i = 0; i < docs.Count; i++)
            {
                var d = docs[i]; d.jobs.StopAll(); d.pather.StopDead();
                d.Position = beds[i == 0 ? 0 : 2].Position + new IntVec3(1, 0, -1);
                d.Rotation = Rot4.North;
                d.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 600000), JobCondition.InterruptForced);
            }
            foreach (int y in Sh.Wait(10)) yield return y;
            foreach (int y in Sh.Take(t, "ward_1")) yield return y;
            Cam.Set(room.CenterCell, 4.3f, 0f, 0.1f);
            foreach (int y in Sh.Take(t, "ward_2")) yield return y;

            // ---- the inspect readout: a bed selected, UI scale 150 percent so the pane is taller and the text readable
            using (t.ScreenHeight(600))
            {
                Find.Selector.ClearSelection();
                Find.Selector.Select(beds[2], false, false);
                Cam.Set(room.CenterCell, 4.9f, 0f, 0.2f);
                foreach (int y in Sh.Take(t, "inspect_cyber", 8)) yield return y;
                Find.Selector.ClearSelection();
                Find.Selector.Select(beds[0], false, false);
                foreach (int y in Sh.Take(t, "inspect_herbal", 8)) yield return y;
            }
            foreach (int y in Sh.Wait(4)) yield return y;

            // ---- the info card of a bed (bigger UI scale: the stat table is small)
            Find.Selector.ClearSelection();
            using (t.ScreenHeight(1080))
            {
                var card = new Dialog_InfoCard(beds[2]);
                Find.WindowStack.Add(card); t.KeepOpen(card);
                foreach (int y in Sh.Take(t, "infocard", 8)) yield return y;
                card.Close(false);
            }
            foreach (int y in Sh.Wait(3)) yield return y;

            // ---- the architect menu: Furniture, the Gen 2 group open
            using (t.ScreenHeight(900))
            {
            Cam.Set(room.CenterCell, 4.2f, 0f, 1.2f);
            Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Architect, false);
            foreach (int y in Sh.Wait(4)) yield return y;
            var arch = Find.MainTabsRoot.OpenTab?.TabWindow as MainTabWindow_Architect;
            t.Check(arch != null, "architect tab open");
            if (arch != null)
            {
                var furn = DefDatabase<DesignationCategoryDef>.GetNamed("Furniture");
                var panelsField = typeof(MainTabWindow_Architect).GetField("desPanelsCached", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var panels = panelsField?.GetValue(arch) as System.Collections.IList;
                object panel = null;
                if (panels != null) foreach (var o in panels) { var def = o.GetType().GetField("def")?.GetValue(o) as DesignationCategoryDef; if (def == furn) panel = o; }
                t.Check(panel != null, "furniture panel found");
                if (panel != null)
                {
                    var click = typeof(MainTabWindow_Architect).GetMethod("ClickedCategory", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    click?.Invoke(arch, new[] { panel });
                }
                foreach (int y in Sh.Wait(6)) yield return y;
                Sh.Tidy();
                foreach (int y in Sh.Take(t, "architect_furniture", 4)) yield return y;
                // the single-bed group opens its flyout
                var dd = T.OurDropdowns().FirstOrDefault();
                if (dd != null)
                {
                    dd.ProcessInput(new Event());
                    foreach (int y in Sh.Wait(4)) yield return y;
                    var fm = Find.WindowStack.Windows.OfType<FloatMenu>().FirstOrDefault();
                    if (fm != null) fm.windowRect = new Rect(UI.screenWidth * 0.30f, UI.screenHeight * 0.30f, fm.windowRect.width, fm.windowRect.height);
                    t.Note("flyout: " + (fm?.GetType().Name ?? "none") + " rect " + (fm != null ? fm.windowRect.ToString() : "-"));
                    foreach (int y in Sh.Take(t, "architect_flyout", 6)) yield return y;
                    foreach (var w in Find.WindowStack.Windows.OfType<FloatMenu>().ToList()) w.Close(false);
                }
                Find.MainTabsRoot.EscapeCurrentTab(false);
            }
            }

            // ---- the settings window: overview and healing
            var kit = T.K;
            using (t.ScreenHeight(720))
            foreach (var page in new[] { "overview", "section:" + HBG2Settings.Healing })
            {
                kit.OpenSettings(page);
                var win = Find.WindowStack.Windows.OfType<Dialog_ModSettings>().LastOrDefault();
                t.KeepOpen(win);
                foreach (int y in Sh.Take(t, "settings_" + page.Replace(':', '_'), 8)) yield return y;
                win?.Close(false);
                foreach (int y in Sh.Wait(2)) yield return y;
            }

            // ---- a short clip: the ward at normal speed, the camera easing in
            Find.Selector.ClearSelection();
            Sh.Speed(TimeSpeed.Normal);
            Cam.Set(room.CenterCell, 5.6f, 0f, 0.2f);
            foreach (int y in Sh.Wait(4)) yield return y;
            foreach (int y in Sh.Clip(t, "clip", 72, 3, i => { Cam.Size = Mathf.Lerp(5.6f, 4.3f, i / 71f); Cam.Apply(); })) yield return y;
            Cam.Off();
            Sh.Pause();
            t.Check(true, "shots done");
        }
    }
}
#endif
