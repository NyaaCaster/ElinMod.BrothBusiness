using System.Collections.Generic;
using HarmonyLib;

[HarmonyPatch(typeof(AI_Haul), nameof(AI_Haul.ListThingsToClean))]
internal static class BrothelGroundHaulPatch
{
    private static void Postfix(List<Thing> result)
    {
        if (result == null || EClass._map?.things == null)
        {
            return;
        }

        foreach (Thing thing in EClass._map.things)
        {
            if (thing.placeState == PlaceState.roaming &&
                !thing.isMasked &&
                thing.id == BrothelSupplies.SemenId &&
                thing.Dist(EClass.pc) > 1)
            {
                result.Add(thing);
            }
        }
    }
}
