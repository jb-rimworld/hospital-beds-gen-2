using JBFramework;
using Verse;
using System.Collections.Generic;

namespace HospitalBedsGen2
{
    // "Prepare for removal" of the Beds section: every Gen 2 bed leaves the game, so a save made afterwards loads without the mod.
    // KitRemoval.RemoveThings covers placed beds (materials refunded), blueprints and frames, packed beds on the ground and packed beds
    // held anywhere (colonists' inventories, carried, caravan cargo, transporters: the whole package goes, never an empty one).
    internal static class HBG2Removal
    {
        static bool Ours(ThingDef d, KitMod k) => HBG2Core.IsGen2Bed(d) || (d?.modContentPack != null && d.modContentPack == k?.Content);

        internal static void Prepare(List<string> report, KitMod k) => KitRemoval.RemoveThings(d => Ours(d, k), report);
    }
}
