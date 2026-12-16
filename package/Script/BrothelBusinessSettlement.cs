using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

internal static class BrothelBusinessRules
{
    internal const int WorkId = 990001;
    internal const int PolicyId = 990002;
    private const string LogPrefix = "[BrothelBusiness] ";

    internal static bool HasBrothelWork(Chara chara)
    {
        return chara != null && chara.ListWorks().Any(work => work.id == WorkId);
    }

    internal static FactionBranch GetCurrentPlayerBranch(Chara worker)
    {
        FactionBranch branch = worker == null ? null : worker.homeBranch;
        if (branch == null || EClass.pc == null || branch != EClass.pc.homeBranch)
        {
            return null;
        }

        return branch;
    }

    internal static bool IsPolicyActive(FactionBranch branch)
    {
        return branch != null && branch.policies != null && branch.policies.IsActive(PolicyId);
    }

    internal static double GetPriceFactor(FactionBranch branch)
    {
        if (!IsPolicyActive(branch))
        {
            return 1.0;
        }

        int value = Math.Max(0, branch.Evalue(PolicyId));
        return 1.0 + 0.05 + 0.005 * Math.Sqrt(value);
    }

    internal static void LogError(string message, Exception exception)
    {
        Debug.LogError(LogPrefix + message + " " + exception);
    }
}

[HarmonyPatch(typeof(TraitChara), "get_CanWhore")]
internal static class BrothelCanWhorePatch
{
    private static void Postfix(TraitChara __instance, ref bool __result)
    {
        if (__result || !(__instance.owner is Chara chara) || EClass.pc == null
            || chara.bio.IsUnderAge(chara) || EClass.pc.bio.IsUnderAge(EClass.pc))
        {
            return;
        }

        __result = BrothelBusinessRules.HasBrothelWork(chara);
    }
}

[HarmonyPatch(typeof(CalcMoney), nameof(CalcMoney.Whore))]
internal static class BrothelWhorePricePatch
{
    private static void Postfix(Chara seller, Chara buyer, ref int __result)
    {
        BrothelServiceSessions.ServiceSession session = BrothelServiceSessions.Current;
        if (session == null || session.Worker != seller || session.Guest != buyer)
        {
            return;
        }

        FactionBranch branch = BrothelBusinessRules.GetCurrentPlayerBranch(session.Worker);
        double adjusted = Math.Floor(__result * BrothelBusinessRules.GetPriceFactor(branch));
        __result = (int)Math.Min(int.MaxValue, Math.Max(0.0, adjusted));
        session.PriceLimit = __result;
    }
}

[HarmonyPatch(typeof(AI_Fuck), nameof(AI_Fuck.Finish))]
internal static class BrothelFinishPatch
{
    private static bool Prefix(AI_Fuck __instance, ref FinishState __state)
    {
        __state = new FinishState(BrothelServiceSessions.Current);
        BrothelServiceSessions.Current = null;
        if (!BrothelServiceSessions.TryGet(__instance, out BrothelServiceSessions.ServiceSession session))
        {
            return true;
        }

        if (session.Finishing)
        {
            return false;
        }

        if (session.Completed || !session.IsValid())
        {
            BrothelServiceSessions.Release(__instance);
            return false;
        }

        session.Finishing = true;
        __state.Session = session;
        __state.Action = __instance;
        __state.CurrencyBefore = session.Worker.GetCurrency();
        __state.AllowanceBefore = session.Worker.c_allowance;
        BrothelServiceSessions.Current = session;
        return true;
    }

    private static void Postfix(FinishState __state)
    {
        if (__state?.Session == null)
        {
            return;
        }

        try
        {
            SettleService(__state);
        }
        catch (Exception exception)
        {
            BrothelBusinessRules.LogError("Failed to settle a completed service.", exception);
        }
    }

    private static Exception Finalizer(Exception __exception, FinishState __state)
    {
        BrothelServiceSessions.Current = __state?.Previous;
        if (__state?.Action != null)
        {
            BrothelServiceSessions.Release(__state.Action);
        }

        return __exception;
    }

    private static void SettleService(FinishState state)
    {
        Chara worker = state.Session.Worker;
        if (worker == null || worker.isDead || state.Session.PriceLimit <= 0)
        {
            return;
        }

        long currencyIncrease = (long)worker.GetCurrency() - state.CurrencyBefore;
        long allowanceIncrease = (long)worker.c_allowance - state.AllowanceBefore;
        long amount = currencyIncrease + allowanceIncrease;
        FactionBranch branch = BrothelBusinessRules.GetCurrentPlayerBranch(worker);

        if (amount <= 0)
        {
            return;
        }

        if (currencyIncrease < 0 || allowanceIncrease < 0 || amount > state.Session.PriceLimit)
        {
            Debug.LogError("[BrothelBusiness] Service proceeds were outside the expected range. Kept the original resident payment.");
            return;
        }

        if (branch == null || amount > int.MaxValue - (long)branch.incomeShop)
        {
            Debug.LogError("[BrothelBusiness] Could not transfer service proceeds to the home business ledger.");
            return;
        }

        if (currencyIncrease > 0)
        {
            worker.ModCurrency(-(int)currencyIncrease);
        }

        worker.c_allowance -= (int)allowanceIncrease;
        branch.incomeShop += (int)amount;
        CreateServiceProducts(worker, 1);
    }

    internal static void CreateServiceProducts(Chara worker, int count, bool effect = true)
    {
        if (worker == null || count <= 0)
        {
            return;
        }

        try
        {
            Thing egg = worker.MakeEgg(effect: effect, num: count, addToZone: false);
            if (egg != null)
            {
                worker.TryPutShared(egg);
            }
        }
        catch (Exception exception)
        {
            BrothelBusinessRules.LogError("Could not create or store service eggs.", exception);
        }

        try
        {
            Thing milk = worker.MakeMilk(effect: effect, num: count, addToZone: false);
            if (milk != null)
            {
                worker.TryPutShared(milk);
            }
        }
        catch (Exception exception)
        {
            BrothelBusinessRules.LogError("Could not create or store service milk.", exception);
        }
    }

    private sealed class FinishState
    {
        internal FinishState(BrothelServiceSessions.ServiceSession previous)
        {
            Previous = previous;
        }

        internal BrothelServiceSessions.ServiceSession Previous { get; }
        internal BrothelServiceSessions.ServiceSession Session { get; set; }
        internal AI_Fuck Action { get; set; }
        internal int CurrencyBefore { get; set; }
        internal int AllowanceBefore { get; set; }
    }
}

[HarmonyPatch(typeof(FactionBranch), nameof(FactionBranch.DailyOutcome))]
internal static class BrothelDailyOutcomePatch
{
    private static void Postfix(FactionBranch __instance, VirtualDate date)
    {
        if (date.IsRealTime || EClass.pc == null || __instance != EClass.pc.homeBranch)
        {
            return;
        }

        try
        {
            SimulateBrothelWork(__instance);
        }
        catch (Exception exception)
        {
            BrothelBusinessRules.LogError("Failed to simulate brothel work for the day.", exception);
        }
    }

    private static void SimulateBrothelWork(FactionBranch branch)
    {
        double priceFactor = BrothelBusinessRules.GetPriceFactor(branch);
        long dailyIncome = 0;

        foreach (Chara worker in branch.members.ToArray())
        {
            if (worker == null || worker.IsPC || worker.IsPCParty || worker.isDead || !worker.ExistsOnMap
                || worker.currentZone != branch.owner || worker.bio.IsUnderAge(worker))
            {
                continue;
            }

            Hobby work = worker.ListWorks().FirstOrDefault(item => item.id == BrothelBusinessRules.WorkId);
            if (work == null)
            {
                continue;
            }

            long efficiency = Math.Max(0L, (long)work.GetEfficiency(worker) * branch.GetProductBonus(worker) / 100L);
            double services = 3.0 * efficiency / 100.0;
            long unitPrice = Math.Min(Math.Max((long)worker.CHA * 6L, 20L), 120L);
            double income = Math.Round(services * unitPrice * priceFactor, MidpointRounding.AwayFromZero);
            dailyIncome = Math.Min(int.MaxValue, dailyIncome + (long)Math.Min(int.MaxValue, income));

            int wholeCount = (int)Math.Min(int.MaxValue, Math.Floor(services));
            double fraction = services - wholeCount;
            if (wholeCount < int.MaxValue && fraction > 0.0 && EClass.rnd(100) < fraction * 100.0)
            {
                wholeCount++;
            }

            if (wholeCount > 0)
            {
                BrothelFinishPatch.CreateServiceProducts(worker, wholeCount, effect: false);
            }
        }

        if (dailyIncome <= 0)
        {
            return;
        }

        long available = int.MaxValue - (long)branch.incomeShop;
        if (dailyIncome > available)
        {
            Debug.LogError("[BrothelBusiness] Daily simulated income exceeded the home business ledger range and was capped.");
            dailyIncome = Math.Max(0, available);
        }

        branch.incomeShop += (int)dailyIncome;
    }
}
