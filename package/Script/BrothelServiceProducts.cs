using System;
using System.Linq;

internal enum BrothelSupply
{
    None,
    Condom,
    Pill
}

internal static class BrothelSupplies
{
    internal const string SemenId = "nyaa_thing_semen";
    internal const string CondomId = "nyaa_thing_condom";
    internal const string PillId = "nyaa_thing_contraceptive_pill";

    internal static bool Matches(Thing item, string id)
    {
        return item != null && item.id == id && item.Num > 0;
    }

    internal static bool Has(Chara worker, string id)
    {
        return worker.things.Any(item => Matches(item, id));
    }

    internal static BrothelSupply Consume(Chara worker)
    {
        Thing item = worker.things.FirstOrDefault(t => Matches(t, CondomId))
            ?? worker.things.FirstOrDefault(t => Matches(t, PillId));
        if (item == null)
        {
            return BrothelSupply.None;
        }

        BrothelSupply supply = item.id == CondomId ? BrothelSupply.Condom : BrothelSupply.Pill;
        item.ModNum(-1);
        return supply;
    }
}

internal sealed class BrothelServiceProducts
{
    internal int Eggs { get; private set; }
    internal int Milk { get; private set; }
    internal int Semen { get; private set; }

    internal void Roll(BrothelServices.Service service, BrothelSupply supply)
    {
        if (supply == BrothelSupply.None && Hit(service.Egg))
        {
            Eggs++;
        }
        if (Hit(service.Milk))
        {
            Milk++;
        }
        if (supply == BrothelSupply.Condom || Hit(service.Semen))
        {
            Semen++;
        }
    }

    private static bool Hit(int chance) => chance == 100 || chance > 0 && EClass.rnd(100) < chance;

    internal void Store(Chara worker, bool effect)
    {
        if (Eggs > 0)
        {
            StoreOne(worker, "_egg", () => worker.MakeEgg(effect: effect, num: Eggs, addToZone: false));
        }
        if (Milk > 0)
        {
            StoreOne(worker, "_milk", () => worker.MakeMilk(effect: effect, num: Milk, addToZone: false));
        }
        if (Semen > 0)
        {
            StoreOne(worker, BrothelSupplies.SemenId, () =>
            {
                Thing item = ThingGen.Create(BrothelSupplies.SemenId).SetNum(Semen);
                item.MakeRefFrom(worker);
                return item;
            });
        }
    }

    private static void StoreOne(Chara worker, string id, Func<Thing> create)
    {
        try
        {
            Thing item = create();
            if (item != null)
            {
                worker.TryPutShared(item);
            }
        }
        catch (Exception exception)
        {
            BrothelBusinessRules.LogError("Could not create or store service product " + id + ".", exception);
        }
    }
}
