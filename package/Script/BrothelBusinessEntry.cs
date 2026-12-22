using System;
using System.Collections.Generic;
using System.Reflection;
using EModding.Helper.Runtime;
using HarmonyLib;
using UnityEngine;

internal static class BrothelBusinessEntry
{
    private const string HarmonyId = "nyaacaster.brothelbusiness";
    private static readonly TypeInfo[] CustomTraits =
    {
        typeof(TraitSpotBrothel).GetTypeInfo(),
        typeof(TraitBrothelBusiness).GetTypeInfo(),
        typeof(TraitBookBrothelLedger).GetTypeInfo()
    };
    private static Harmony harmony;

    public static void EScriptLoad()
    {
        if (harmony != null)
        {
            return;
        }

        try
        {
            harmony = new Harmony(HarmonyId);
            RegisterCustomTrait();
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            int migrated = BrothelThingIdMigration.MigrateRecipeReferences();
            if (migrated > 0)
            {
                Debug.Log("[BrothelBusiness] Migrated " + migrated + " legacy recipe references during script load.");
            }
            Debug.Log("[BrothelBusiness] P5 script entry loaded.");
        }
        catch (System.Exception exception)
        {
            harmony?.UnpatchSelf();
            harmony = null;
            UnregisterCustomTrait();
            Debug.LogError("[BrothelBusiness] Script entry failed to load: " + exception);
            throw;
        }
    }

    public static void EScriptUnload()
    {
        harmony?.UnpatchSelf();
        harmony = null;
        UnregisterCustomTrait();
        Debug.Log("[BrothelBusiness] P5 script entry unloaded.");
    }

    private static void RegisterCustomTrait()
    {
        foreach (TypeInfo traitType in CustomTraits)
        {
            ClearTraitCaches(traitType.Name);
            TypeQualifier.Declared.Add(traitType);
            ClassCache.modTypes.Add(traitType);
        }
    }

    private static void UnregisterCustomTrait()
    {
        foreach (TypeInfo traitType in CustomTraits)
        {
            TypeQualifier.Declared.Remove(traitType);
            ClassCache.modTypes.Remove(traitType);
            ClearTraitCaches(traitType.Name);
        }
    }

    private static void ClearTraitCaches(string name)
    {
        ClassCache.caches.dict.Remove(name);
        FieldInfo cacheField = typeof(TypeQualifier).GetField("_qualifiedResults", BindingFlags.NonPublic | BindingFlags.Static);
        var qualifiedTypes = cacheField?.GetValue(null) as IDictionary<string, Type>;
        qualifiedTypes?.Remove(name);
    }
}

public class TraitSpotBrothel : TraitSpot
{
    public override int radius => 4;

    public override void TrySetAct(ActPlan plan)
    {
        base.TrySetAct(plan);
        if (BrothelRestraints.IsAtPlayerHome() && BrothelArea.IsBoard(owner.Thing))
        {
            plan.TrySetAct(BrothelWorkUI.AssignLabel.Value, () =>
            {
                BrothelWorkUI.OpenAssignments(owner.Thing);
                return false;
            }, owner);
        }
    }
}
