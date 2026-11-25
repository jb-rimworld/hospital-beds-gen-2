using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace HospitalBedsGen2
{
    // "Prepare for removal" of the Beds section: every Gen 2 bed leaves the game, so a save made afterwards loads without the mod.
    internal static class HBG2Removal
    {
        static bool Ours(ThingDef d, KitMod k) => HBG2Core.IsGen2Bed(d) || (d?.modContentPack != null && d.modContentPack == k?.Content);

        internal static void Prepare(List<string> report, KitMod k)
        {
            // Minified beds that are NOT on the ground (in a colonist's inventory, carried, in a caravan or a transporter) go first, whole:
            // KitRemoval.RemoveThings destroys the bed inside such a held package but leaves the empty package behind, which then logs
            // "MinifiedThing with null InnerThing" on its next tick (FW request "After the freeze" 4).
            int n = 0;
            try
            {
                var held = new List<Thing>();
                foreach (var map in Find.Maps.ToList()) { var l = new List<Thing>(); ThingOwnerUtility.GetAllThingsRecursively(map, l, true); held.AddRange(l); }
                foreach (var c in Find.WorldObjects.Caravans.ToList()) { var l = new List<Thing>(); ThingOwnerUtility.GetAllThingsRecursively(c, l, true); held.AddRange(l); }
                foreach (var t in held.Distinct().OfType<MinifiedThing>().ToList())
                {
                    if (t.Destroyed || t.Spawned || t.InnerThing == null || !Ours(t.InnerThing.def, k)) continue;
                    try { t.holdingOwner?.Remove(t); } catch { }
                    if (!t.Destroyed) t.Destroy(DestroyMode.Vanish);
                    n++;
                }
            }
            catch (Exception e) { report.Add("HBG2.Removal.HeldFailed".Translate(e.Message)); }
            if (n > 0) report.Add("HBG2.Removal.Held".Translate(n));

            KitRemoval.RemoveThings(d => Ours(d, k), report);
        }
    }
}
