using System.Collections.Generic;

internal static class BrothelServices
{
    internal sealed class Service
    {
        internal Service(int bit, string cn, string en, string jp, int price, int stamina, int egg, int semen)
        {
            Bit = 1 << bit;
            Name = new BrothelText(cn, en, jp);
            Price = price;
            Stamina = stamina;
            Egg = egg;
            Semen = semen;
        }

        internal int Bit { get; }
        internal BrothelText Name { get; }
        internal int Price { get; }
        internal int Stamina { get; }
        internal int Egg { get; }
        internal int Semen { get; }
        internal int Milk => 50;

        internal int Cost(TraitShackle device)
        {
            int factor = device?.owner.id == "torture_horse" ? 120 : 100;
            return BrothelBusinessRules.BaseStaminaCost * Stamina * factor / 10000;
        }
    }

    private static readonly Service[] definitions =
    {
        new(0, "抚摸", "Caress", "愛撫", 50, 20, 0, 100),
        new(1, "手奉", "Hand service", "手奉仕", 50, 20, 0, 100),
        new(2, "口奉", "Oral service", "口奉仕", 80, 50, 0, 50),
        new(3, "本番", "Intercourse", "本番", 100, 100, 50, 50),
        new(4, "菊入", "Anal service", "菊入れ", 120, 120, 0, 50),
        new(5, "调教", "Discipline", "調教", 150, 200, 0, 100),
        new(6, "灌肠", "Enema", "浣腸", 150, 200, 0, 50)
    };

    internal static int LegalMask(TraitShackle device)
    {
        return device == null ? 0x1F : device.owner.id == "torture_horse" ? 0x65 : 0x7D;
    }

    internal static IEnumerable<Service> Available(Chara worker, TraitShackle device, bool affordable = false)
    {
        if (worker.isRestrained != (device != null))
        {
            yield break;
        }

        int mask = LegalMask(device) & BrothelWorkerSettings.GetMask(worker, device);
        foreach (Service service in definitions)
        {
            if ((mask & service.Bit) != 0 && (!affordable || device != null || worker.stamina.value >= service.Cost(null)))
            {
                yield return service;
            }
        }
    }

    internal static IEnumerable<Service> Legal(TraitShackle device)
    {
        int mask = LegalMask(device);
        foreach (Service service in definitions)
        {
            if ((mask & service.Bit) != 0)
            {
                yield return service;
            }
        }
    }
}

internal sealed class BrothelText
{
    private readonly string cn;
    private readonly string en;
    private readonly string jp;

    internal BrothelText(string cn, string en, string jp)
    {
        this.cn = cn;
        this.en = en;
        this.jp = jp;
    }

    internal string Value => Lang.langCode == "CN" ? cn : Lang.langCode == "JP" ? jp : en;
}
