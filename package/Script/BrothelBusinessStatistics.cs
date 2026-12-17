using System;
using System.Linq;

internal static class BrothelBusinessStatistics
{
    private const string Prefix = "BrothelBusiness.P5.";
    private const string PersonalPopularity = Prefix + "Popularity";
    private const string BusinessTotal = Prefix + "Business.TotalServices";
    private const string BusinessPopularity = Prefix + "Business.Popularity";

    internal static readonly string[] BodyKeys =
    {
        Prefix + "Body.Mouth", Prefix + "Body.Breast", Prefix + "Body.Crotch", Prefix + "Body.Butt"
    };

    private static readonly string[] ServiceKeys = BrothelServices.All
        .Select(service => Prefix + "Service." + service.Index).ToArray();

    private static readonly int[] DevelopmentThresholds = { 21, 144, 515, 1134, 2000 };
    private static readonly int[] BusinessThresholds = { 101, 719, 2575, 5669, 10000 };
    private static readonly BrothelText Poor = new("差评", "Poor", "不評");
    private static readonly BrothelText Normal = new("普通", "Average", "普通");
    private static readonly BrothelText Good = new("好评", "Good", "好評");
    private static readonly BrothelText Exceptional = new("绝伦", "Exceptional", "絶倫");

    internal static long TotalServices(Chara worker) => ServiceKeys.Sum(key => (long)worker.GetInt(key));
    internal static int ServiceCount(Chara worker, BrothelServices.Service service) => worker.GetInt(ServiceKeys[service.Index]);
    internal static int Popularity(Chara worker) => worker.GetInt(PersonalPopularity);
    internal static int TotalBusinessServices => EClass.pc.GetInt(BusinessTotal);
    internal static int TotalBusinessPopularity => EClass.pc.GetInt(BusinessPopularity);

    internal static int GetDevelopmentRank(int value) => GetRank(value, DevelopmentThresholds);
    internal static int GetBusinessRank(int value) => GetRank(value, BusinessThresholds);

    private static int GetRank(int value, int[] thresholds)
    {
        int rank = 0;
        while (rank < thresholds.Length && value >= thresholds[rank])
        {
            rank++;
        }
        return rank;
    }

    internal static BrothelText RecordService(Chara worker, FactionBranch branch, BrothelServices.Service service)
    {
        if (branch == null || BrothelBusinessRules.GetCurrentPlayerBranch(worker) != branch)
        {
            throw new InvalidOperationException("The resident must belong to the service branch.");
        }

        Add(worker, ServiceKeys[service.Index], 1);
        int rank = Grow(worker, BodyKeys[0], service.Mouth);
        rank = Math.Max(rank, Grow(worker, BodyKeys[1], service.Breast));
        rank = Math.Max(rank, Grow(worker, BodyKeys[2], service.Crotch));
        rank = Math.Max(rank, Grow(worker, BodyKeys[3], service.Butt));

        (BrothelText rating, int popularity) = rank switch
        {
            5 => (Exceptional, 10),
            3 or 4 => (Good, 5),
            0 => (Poor, 0),
            _ => (Normal, 2)
        };

        Add(worker, PersonalPopularity, popularity);
        Add(EClass.pc, BusinessTotal, 1);
        Add(EClass.pc, BusinessPopularity, popularity);
        return rating;
    }

    private static int Grow(Chara worker, string key, int amount)
        => amount == 0 ? -1 : GetDevelopmentRank(Add(worker, key, amount));

    private static int Add(Card card, string key, int amount)
    {
        int value = card.GetInt(key);
        if (amount > 0)
        {
            value = (int)Math.Min(int.MaxValue, (long)value + amount);
            card.SetInt(key, value);
        }
        return value;
    }
}
