using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

public class TraitBrothelBusiness : TraitUniqueMerchant
{
    private const ShopType BrothBusiness = (ShopType)1000;
    private bool restocking;

    public override ShopType ShopType => BrothBusiness;
    public override CurrencyType CurrencyType => CurrencyType.Money2;
    public override int RestockDay => 5;

    public override void OnBarter(bool reroll = false)
    {
        if (restocking)
        {
            return;
        }

        restocking = true;
        var pending = new List<Thing>();
        Thing newChest = null;
        try
        {
            Thing chest = owner.things.Find("chest_merchant");
            if (chest == null)
            {
                newChest = ThingGen.Create("chest_merchant");
                chest = owner.AddThing(newChest, tryStack: false);
                if (chest.parent != owner)
                {
                    throw new InvalidOperationException("Could not attach the merchant chest.");
                }
            }
            chest.c_lockLv = 0;
            if (newChest == null && EClass.world.date.GetRaw() < owner.c_dateStockExpire)
            {
                return;
            }

            foreach (var product in BrothelMerchant.Products)
            {
                if (chest.things.Any(product.Matches))
                {
                    continue;
                }
                Thing book = product.Create();
                if (book != null)
                {
                    pending.Add(book);
                }
                if (!product.Matches(book) || book.Num != 1)
                {
                    throw new InvalidOperationException("Invalid merchant stock for " + product.Target);
                }
            }
            foreach (Thing book in pending)
            {
                chest.AddThing(book, false);
                if (book.parent != chest)
                {
                    var product = BrothelMerchant.Products.First(entry => entry.Matches(book));
                    throw new InvalidOperationException("Could not stock " + product.Target);
                }
            }
            owner.c_dateStockExpire = EClass.world.date.GetRaw(24 * RestockDay);
            owner.isRestocking = true;
        }
        catch (Exception exception)
        {
            foreach (Thing book in pending)
            {
                book.Destroy();
            }
            newChest?.Destroy();
            BrothelBusinessRules.LogError("Could not restock Catherine's shop.", exception);
        }
        finally
        {
            restocking = false;
        }
    }
}

internal static class BrothelMerchant
{
    internal const string CharacterId = "bb_catherine";
    private const string TownId = "derphy";
    private const string PlacementKey = "BrothelBusiness.P4.InitialPlaced";

    internal static readonly Product[] Products =
    {
        new Product("nyaa_thing_brothel_sign", 1),
        new Product(BrothelSupplies.PillId, 2),
        new Product(BrothelSupplies.CondomId, 3),
        new Product(BrothelLedger.Id, 5, isItem: true),
        new Product(null, 10)
    };

    internal sealed class Product
    {
        private readonly string recipeId;
        private readonly string itemId;
        internal int Price { get; }
        internal string Target => itemId ?? recipeId ?? BrothelBusinessRules.PolicyId.ToString();

        internal Product(string id, int price, bool isItem = false)
        {
            itemId = isItem ? id : null;
            recipeId = isItem ? null : id;
            Price = price;
        }

        internal bool Matches(Thing book)
        {
            if (itemId != null)
            {
                return book?.id == itemId;
            }
            return book != null && (recipeId == null
                ? book.id == "book_plan" && book.refVal == BrothelBusinessRules.PolicyId
                : book.id == "rp_random" && book.GetStr(53) == recipeId);
        }

        internal Thing Create()
        {
            if (itemId != null)
            {
                return ThingGen.Create(itemId);
            }
            return recipeId == null
                ? ThingGen.CreatePlan(BrothelBusinessRules.PolicyId)
                : ThingGen.CreateRecipe(recipeId);
        }

        internal bool MatchesRecipe(string id) => recipeId != null && recipeId == id;
    }

    [HarmonyPatch(typeof(RecipeManager), nameof(RecipeManager.ComeUpWithRecipe))]
    private static class RecipeDiscovery
    {
        private static bool Prefix(RecipeManager __instance, string idRecipe)
        {
            return !Products.Any(product => product.MatchesRecipe(idRecipe))
                || __instance.knownRecipes.ContainsKey(idRecipe);
        }
    }

    [HarmonyPatch]
    private static class InitialPlacement
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Zone), nameof(Zone.Activate))]
        private static void AfterZoneActivate(Zone __instance)
        {
            TryPlace(__instance);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(CustomCharaContent), nameof(CustomCharaContent.OnGameLoad))]
        private static void AfterContentLoad(CustomCharaContent __instance)
        {
            if (__instance.SourceId == CharacterId)
            {
                TryPlace(EClass._zone);
            }
        }

        private static void TryPlace(Zone zone)
        {
            if (zone == null || zone != EClass._zone || zone.id != TownId)
            {
                return;
            }

            var merchants = EClass.game.cards.globalCharas.Values
                .Where(chara => chara.id == CharacterId).ToList();
            if (merchants.Count > 1)
            {
                UnityEngine.Debug.LogWarning("[BrothelBusiness] Duplicate Catherine instances: "
                    + string.Join(", ", merchants.Select(chara => chara.uid + "@" + chara.currentZone?.id)));
                return;
            }
            Chara merchant = merchants.FirstOrDefault();
            if (merchant == null || merchant.homeZone != zone || !merchant.IsAliveInCurrentZone
                || merchant.IsPCFaction || merchant.GetInt(PlacementKey) != 0)
            {
                return;
            }

            Point target = new Point(92, 71);
            Point destination = IsAvailable(target, merchant) ? target : FindNearest(target, merchant);
            if (destination == null)
            {
                return;
            }
            if (!merchant.pos.Equals(destination.x, destination.z))
            {
                merchant.MoveImmediate(destination, focus: false, cancelAI: false);
            }
            if (merchant.pos.Equals(destination.x, destination.z))
            {
                merchant.SetInt(PlacementKey, 1);
            }
        }

        private static Point FindNearest(Point target, Chara merchant)
        {
            Point nearest = null;
            int bestDistance = int.MaxValue;
            for (int z = 0; z < EClass._map.Height; z++)
            {
                for (int x = 0; x < EClass._map.Width; x++)
                {
                    int dx = x - target.x;
                    int dz = z - target.z;
                    int distance = dx * dx + dz * dz;
                    if (distance >= bestDistance)
                    {
                        continue;
                    }
                    Point candidate = new Point(x, z);
                    if (IsAvailable(candidate, merchant))
                    {
                        nearest = candidate;
                        bestDistance = distance;
                    }
                }
            }
            return nearest;
        }

        private static bool IsAvailable(Point point, Chara merchant)
        {
            return point.IsValid && point.x < EClass._map.Width && point.z < EClass._map.Height
                && point.cell.HasFloor && !point.cell.HasBlock && !point.IsBlocked
                && !point.Charas.Any(chara => chara != merchant);
        }
    }
}
