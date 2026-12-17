using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

internal static class BrothelBusinessRules
{
    internal const int WorkId = 990001;
    internal const int PolicyId = 990002;
    internal const int BaseStaminaCost = 10;
    private const string LogPrefix = "[BrothelBusiness] ";

    internal static bool HasBrothelWork(Chara chara)
    {
        // ListWorks reuses a shared list, including during work tooltip and scheduling enumeration.
        return chara != null && chara.memberType != FactionMemberType.Livestock
            && chara._works?.Contains(WorkId) == true;
    }

    internal static FactionBranch GetCurrentPlayerBranch(Chara worker)
    {
        return worker?.IsPCFaction == true && IsPlayerBranch(worker.homeBranch) ? worker.homeBranch : null;
    }

    internal static bool IsPlayerBranch(FactionBranch branch)
        => EClass.pc != null && branch?.owner?.IsPCFaction == true;

    internal static FactionBranch ActivePlayerBranch
        => EClass._map != null && IsPlayerBranch(EClass._zone?.branch) ? EClass._zone.branch : null;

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
        if (session?.Service == null || session.Worker != seller || session.Guest != buyer)
        {
            return;
        }

        double adjusted = Math.Floor(__result * BrothelBusinessRules.GetPriceFactor(session.Branch)
            * session.Service.Price / 100.0);
        __result = (int)Math.Min(int.MaxValue, Math.Max(0.0, adjusted));
        session.PriceLimit = __result;
    }
}

[HarmonyPatch(typeof(AI_Fuck), nameof(AI_Fuck.Finish))]
internal static class BrothelFinishPatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        MethodInfo rnd = AccessTools.Method(typeof(EClass), nameof(EClass.rnd), new[] { typeof(int) });
        MethodInfo skip = AccessTools.Method(typeof(BrothelFinishPatch), nameof(SkipDisease));
        var matches = new List<int>();
        for (int i = 2; i + 13 < code.Count; i++)
        {
            if (code[i].LoadsConstant(15L)
                && code[i + 1].Calls(rnd)
                && IsTrueBranch(code[i + 2])
                && code[i + 4].LoadsConstant(1216L)
                && code[i + 6].operand is MethodInfo hasElement && hasElement.Name == "HasElement"
                && IsTrueBranch(code[i + 7])
                && code[i + 9].LoadsConstant(200L)
                && code[i + 11].operand is MethodInfo add && add.Name == "AddCondition"
                && add.IsGenericMethod && add.GetGenericArguments()[0] == typeof(ConDisease)
                && code[i + 12].opcode == OpCodes.Pop
                && code[i + 13].labels.Contains((Label)code[i + 2].operand)
                && code[i + 13].labels.Contains((Label)code[i + 7].operand))
            {
                matches.Add(i);
            }
        }

        if (matches.Count != 1)
        {
            throw new InvalidOperationException("AI_Fuck.Finish: expected one ConDisease branch for Elin 0.23.362.1.");
        }

        int entry = matches[0];
        var loadAction = new CodeInstruction(OpCodes.Ldarg_0);
        loadAction.labels.AddRange(code[entry].labels);
        loadAction.blocks.AddRange(code[entry].blocks);
        code[entry].labels.Clear();
        code[entry].blocks.Clear();
        code.InsertRange(entry, new[]
        {
            loadAction, new CodeInstruction(OpCodes.Call, skip),
            new CodeInstruction(OpCodes.Brtrue, code[entry + 2].operand)
        });
        return code;
    }

    private static bool IsTrueBranch(CodeInstruction instruction)
    {
        return instruction.opcode == OpCodes.Brtrue || instruction.opcode == OpCodes.Brtrue_S;
    }

    private static bool SkipDisease(AI_Fuck action)
    {
        return action.variation == AI_Fuck.Variation.Normal
            && BrothelServiceSessions.TryGet(action, out var session)
            && session == BrothelServiceSessions.Current
            && session.Supply == BrothelSupply.Condom;
    }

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

        if (!session.Started || !session.IsValid(requireAdjacent: true))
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
        FactionBranch branch = state.Session.Branch;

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
        try
        {
            BrothelText rating = BrothelBusinessStatistics.RecordService(worker, branch, state.Session.Service);
            WriteTradeLog(state.Session, (int)amount, rating);
            var products = new BrothelServiceProducts();
            products.Roll(state.Session.Service, state.Session.Supply);
            products.Store(worker, effect: true);
        }
        finally
        {
            worker.stamina.Mod(-state.Session.StaminaCost);
        }
    }

    private static void WriteTradeLog(BrothelServiceSessions.ServiceSession session, int amount, BrothelText rating)
    {
        try
        {
            Msg.SayRaw(TradeLogText(session, amount, rating));
        }
        catch (Exception exception)
        {
            BrothelBusinessRules.LogError("Could not show the service transaction message.", exception);
        }
        try
        {
            session.Branch.LogRaw(TradeLogText(session, amount, rating));
        }
        catch (Exception exception)
        {
            BrothelBusinessRules.LogError("Could not write the home transaction log.", exception);
        }
    }

    private static readonly BrothelText TradeTemplate = new(
        "{0}花费{3}购买了{1}的『{2}』服务。评价：{4}",
        "{0} paid {3} for {1}'s {2} service. Rating: {4}",
        "{0}は{1}の「{2}」サービスに{3}を支払った。評価：{4}");

    private static string TradeLogText(BrothelServiceSessions.ServiceSession session, int amount, BrothelText rating)
    {
        return string.Format(TradeTemplate.Value, session.Guest.Name, session.Worker.Name,
            session.Service.Name.Value, Lang._currency(amount, "money"),
            rating.Value);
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
        if (date.IsRealTime || !BrothelBusinessRules.IsPlayerBranch(__instance)
            || __instance.owner != EClass._zone || EClass._map == null)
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

        var workers = branch.members.Concat(EClass._map.charas.Where(BrothelRestraints.IsWorking))
            .Where(worker => worker != null)
            .GroupBy(worker => worker.uid)
            .Select(group => group.First())
            .ToArray();
        foreach (Chara worker in workers)
        {
            if (BrothelBusinessRules.GetCurrentPlayerBranch(worker) != branch
                || worker.IsPC || worker.IsPCParty || worker.isDead || !worker.ExistsOnMap
                || worker.currentZone != branch.owner || worker.bio.IsUnderAge(worker))
            {
                continue;
            }

            if (!BrothelArea.WorkBoards(worker).Any())
            {
                continue;
            }

            TraitShackle device = BrothelRestraints.GetDevice(worker);
            BrothelWorkerSettings.InitializeRestraint(worker, device);
            var choices = BrothelServices.Available(worker, device).ToArray();
            if (choices.Length == 0)
            {
                continue;
            }
            Hobby work = worker.ListWorks().FirstOrDefault(item => item.id == BrothelBusinessRules.WorkId);
            work ??= new Hobby { id = BrothelBusinessRules.WorkId };
            long efficiency = Math.Max(0L, (long)work.GetEfficiency(worker) * branch.GetProductBonus(worker) / 100L);
            double services = 3.0 * efficiency / 100.0;
            long unitPrice = Math.Min(Math.Max((long)worker.CHA * 6L, 20L), 120L);
            double averageMultiplier = choices.Sum(service => service.Price) / (100.0 * choices.Length);
            double income = Math.Round(services * unitPrice * priceFactor * averageMultiplier, MidpointRounding.AwayFromZero);
            dailyIncome = Math.Min(int.MaxValue, dailyIncome + (long)Math.Min(int.MaxValue, income));

            int wholeCount = (int)Math.Min(int.MaxValue, Math.Floor(services));
            int remainder = (int)((efficiency % 100L) * 3L % 100L);
            if (wholeCount < int.MaxValue && remainder > 0 && EClass.rnd(100) < remainder)
            {
                wholeCount++;
            }

            var products = new BrothelServiceProducts();
            for (int i = 0; i < wholeCount; i++)
            {
                var service = choices[EClass.rnd(choices.Length)];
                BrothelBusinessStatistics.RecordService(worker, branch, service);
                products.Roll(service, BrothelSupplies.Consume(worker));
            }
            products.Store(worker, effect: false);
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
