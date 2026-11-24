using HarmonyLib;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // A moved Gen 2 bed keeps its mode. Vanilla Building_Bed.DeSpawn (every mode but WillReplace: minify, reinstall, despawn) sets
    // Medical = false and alreadySetDefaultMed = false, so SpawnSetup applies bed_defaultMedical again at the new spot. With "new beds
    // start as ward beds" on, a personal bed that was moved would turn into a ward bed and drop its owners (the Medical setter removes
    // them right after CompAssignableToPawn put them back). So for Gen 2 beds the mode the bed had before is written back and marked as
    // already set: a personal bed stays personal with its owners, a ward bed stays a ward bed. Both fields are saved by vanilla, so a
    // minified bed carried across a save keeps its mode too. Owner type (prisoner/slave) is vanilla's business and stays as vanilla does it.
    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.DeSpawn))]
    public static class Patch_BedKeepsModeWhenMoved
    {
        static readonly AccessTools.FieldRef<Building_Bed, bool> medicalInt = AccessTools.FieldRefAccess<Building_Bed, bool>("medicalInt");
        static readonly AccessTools.FieldRef<Building_Bed, bool> alreadySetDefaultMed = AccessTools.FieldRefAccess<Building_Bed, bool>("alreadySetDefaultMed");

        // __state: -1 = not ours / replaced in place, 0 = was personal, 1 = was a ward bed.
        static void Prefix(Building_Bed __instance, DestroyMode mode, out int __state)
        {
            __state = -1;
            if (mode == DestroyMode.WillReplace || __instance == null || !HBG2Core.IsGen2Bed(__instance.def)) return;
            __state = __instance.Medical ? 1 : 0;
        }

        static void Postfix(Building_Bed __instance, int __state)
        {
            if (__state < 0 || __instance.Destroyed) return;   // a destroyed bed never comes back
            medicalInt(__instance) = __state == 1 && __instance.def.building.bed_canBeMedical;
            alreadySetDefaultMed(__instance) = true;
        }
    }
}
