using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

internal static class BrothelThingIdMigration
{
    private const string RecipeBookId = "rp_random";
    private static readonly Dictionary<string, string> LegacyThingIds = new Dictionary<string, string>
    {
        ["990003"] = "nyaa_thing_brothel_sign",
        ["990004"] = "nyaa_thing_semen",
        ["990005"] = "nyaa_thing_condom",
        ["990006"] = "nyaa_thing_contraceptive_pill",
        ["990007"] = "nyaa_thing_brothel_ledger"
    };

    internal static bool TryMigrateCard(Card card)
    {
        if (card == null)
        {
            return false;
        }

        bool migrated = false;
        if (TryGetNewThingId(card.id, out string newThingId))
        {
            card.id = newThingId;
            migrated = true;
        }

        if (card.id == RecipeBookId && TryGetNewThingId(card.GetStr(53), out string newRecipeId))
        {
            card.SetStr(53, newRecipeId);
            migrated = true;
        }

        string customContentId = card.GetStr("custom_content_id");
        const string thingPrefix = "Thing/";
        if (customContentId != null && customContentId.StartsWith(thingPrefix, StringComparison.Ordinal)
            && TryGetNewThingId(customContentId.Substring(thingPrefix.Length), out string newCustomContentId))
        {
            card.SetStr("custom_content_id", thingPrefix + newCustomContentId);
            migrated = true;
        }

        if (migrated)
        {
            Debug.Log("[BrothelBusiness] Migrated a legacy Thing or recipe reference on card " + card.uid + ".");
        }

        return migrated;
    }

    internal static int MigrateRecipeReferences()
    {
        Player player = EClass.game?.player;
        RecipeManager recipes = player?.recipes;
        if (recipes == null)
        {
            return 0;
        }

        int migrated = 0;
        migrated += MigrateKnownRecipes(recipes.knownRecipes);
        migrated += MigrateSet(recipes.knownIngredients);
        migrated += MigrateSet(recipes.craftedRecipes);
        migrated += MigrateSet(recipes.hoveredRecipes);
        migrated += MigrateSet(recipes.newRecipes);
        migrated += MigrateLastIngredients(recipes.lastIngredients);
        migrated += MigrateLastRecipes(player.lastRecipes);
        return migrated;
    }

    private static bool TryGetNewThingId(string oldThingId, out string newThingId)
    {
        if (oldThingId == null)
        {
            newThingId = null;
            return false;
        }

        return LegacyThingIds.TryGetValue(oldThingId, out newThingId);
    }

    private static int MigrateKnownRecipes(Dictionary<string, int> values)
    {
        if (values == null)
        {
            return 0;
        }

        int migrated = 0;
        foreach (KeyValuePair<string, string> mapping in LegacyThingIds)
        {
            if (!values.TryGetValue(mapping.Key, out int legacyValue))
            {
                continue;
            }

            if (values.TryGetValue(mapping.Value, out int currentValue))
            {
                values[mapping.Value] = Math.Max(currentValue, legacyValue);
            }
            else
            {
                values[mapping.Value] = legacyValue;
            }

            values.Remove(mapping.Key);
            migrated++;
        }

        return migrated;
    }

    private static int MigrateLastIngredients(Dictionary<string, List<int>> values)
    {
        if (values == null)
        {
            return 0;
        }

        int migrated = 0;
        foreach (KeyValuePair<string, string> mapping in LegacyThingIds)
        {
            if (!values.TryGetValue(mapping.Key, out List<int> legacyIngredients))
            {
                continue;
            }

            if (values.TryGetValue(mapping.Value, out List<int> currentIngredients))
            {
                if (legacyIngredients != null && currentIngredients == null)
                {
                    values[mapping.Value] = legacyIngredients;
                }
                else if (legacyIngredients != null)
                {
                    foreach (int ingredient in legacyIngredients)
                    {
                        if (!currentIngredients.Contains(ingredient))
                        {
                            currentIngredients.Add(ingredient);
                        }
                    }
                }
            }
            else
            {
                values[mapping.Value] = legacyIngredients;
            }

            values.Remove(mapping.Key);
            migrated++;
        }

        return migrated;
    }

    private static int MigrateSet(HashSet<string> values)
    {
        if (values == null)
        {
            return 0;
        }

        int migrated = 0;
        foreach (KeyValuePair<string, string> mapping in LegacyThingIds)
        {
            if (!values.Remove(mapping.Key))
            {
                continue;
            }

            values.Add(mapping.Value);
            migrated++;
        }

        return migrated;
    }

    private static int MigrateLastRecipes(Dictionary<string, string> values)
    {
        if (values == null)
        {
            return 0;
        }

        int migrated = 0;
        foreach (KeyValuePair<string, string> mapping in LegacyThingIds)
        {
            if (values.TryGetValue(mapping.Key, out string legacyRecipe))
            {
                values.Remove(mapping.Key);
                if (!values.ContainsKey(mapping.Value))
                {
                    values[mapping.Value] = legacyRecipe;
                }
                migrated++;
            }
        }

        foreach (string key in values.Keys.ToArray())
        {
            if (TryGetNewThingId(values[key], out string newRecipeId))
            {
                values[key] = newRecipeId;
                migrated++;
            }
        }

        return migrated;
    }
}

[HarmonyPatch(typeof(Card), "_OnDeserialized")]
internal static class BrothelCardThingIdMigrationPatch
{
    private static void Prefix(Card __instance)
    {
        try
        {
            BrothelThingIdMigration.TryMigrateCard(__instance);
        }
        catch (Exception exception)
        {
            Debug.LogError("[BrothelBusiness] Card Thing ID migration failed: " + exception);
        }
    }
}

[HarmonyPatch(typeof(Game), nameof(Game.Load), new[] { typeof(string), typeof(bool) })]
internal static class BrothelRecipeThingIdMigrationPatch
{
    private static void Postfix()
    {
        try
        {
            int migrated = BrothelThingIdMigration.MigrateRecipeReferences();
            if (migrated > 0)
            {
                Debug.Log("[BrothelBusiness] Migrated " + migrated + " legacy recipe references.");
            }
        }
        catch (Exception exception)
        {
            Debug.LogError("[BrothelBusiness] Recipe Thing ID migration failed: " + exception);
        }
    }
}
