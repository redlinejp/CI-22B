using HarmonyLib;

namespace CI22B
{
    public sealed partial class Plugin
    {
        // One initial allocation for legacy missions. A mission explicitly
        // assigning CI-22B stock (including zero) remains authoritative.
        // From here on the game handles both keys independently: purchases,
        // returns, losses, resupply, queued reservations and faction totals.
        [HarmonyPatch(typeof(FactionHQ),"OnMissionLoad")]
        static class AllocateAirframes
        {
            static void Postfix(FactionHQ __instance)
            {
                if(!InMission() || !Allowed(__instance) ||
                   __instance.AircraftSupply.ContainsKey(variant) ||
                   !__instance.AircraftSupply.ContainsKey(stock))return;
                int count=__instance.GetUnitSupply(stock);
                if(count>=0)__instance.ModifyUnitSupply(variant,count);
            }
        }
    }
}
