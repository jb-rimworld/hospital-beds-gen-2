using System;
using HarmonyLib;
using Verse;

namespace HospitalBedsGen2
{
    [StaticConstructorOnStartup]
    public static class HarmonyInit
    {
        static HarmonyInit()
        {
            var h = new Harmony("juliusberger.hospitalbedsgen2");

            // Patch each class independently so one failure can't disable the rest.
            SafePatch(h, typeof(Patch_Hediff_Injury_Heal));
            SafePatch(h, typeof(Patch_HediffComp_SeverityPerDay));
            SafePatch(h, typeof(Patch_BedDrawColor));
            // The build-menu groups need this patch for the material menu (see Patch_DropdownStuffMenu). If it
            // cannot be applied, the groups stay off and the beds remain flat buttons: never a bed without a material menu.
            HBG2Features.DropdownPatchOk = SafePatch(h, typeof(Patch_DropdownStuffMenu));

            try
            {
                DefMutator.ApplyAll();
            }
            catch (Exception e)
            {
                Log.Error("[HospitalBedsGen2] Applying def mutations failed: " + e);
            }
        }

        private static bool SafePatch(Harmony h, Type patchClass)
        {
            try
            {
                h.CreateClassProcessor(patchClass).Patch();
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[HospitalBedsGen2] Failed to apply patch " + patchClass.Name + ": " + e);
                return false;
            }
        }
    }
}
