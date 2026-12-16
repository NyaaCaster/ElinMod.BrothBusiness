using HarmonyLib;

internal static class BrothelWorkerSettings
{
    private const string Prefix = "BrothelBusiness.P3.";
    private const string BoardKey = Prefix + "BoardUid";
    private const string NormalKey = Prefix + "NormalMask";
    private const string RestrainedKey = Prefix + "RestrainedMask";
    private const int Initialized = 0x80;

    internal static int BoardUid(Chara worker) => worker.GetInt(BoardKey);

    internal static void SetBoard(Chara worker, int uid) => worker.SetInt(BoardKey, uid);

    internal static int GetMask(Chara worker, TraitShackle device)
    {
        int value = worker.GetInt(device == null ? NormalKey : RestrainedKey);
        return value == 0 ? device == null ? 0x07 : BrothelServices.LegalMask(device) : value & 0x7F;
    }

    internal static void SetMask(Chara worker, TraitShackle device, int mask)
    {
        worker.SetInt(device == null ? NormalKey : RestrainedKey, Initialized | (mask & 0x7F));
    }

    internal static void InitializeRestraint(Chara worker, TraitShackle device)
    {
        if (device != null && worker.GetInt(RestrainedKey) == 0)
        {
            SetMask(worker, device, BrothelServices.LegalMask(device));
        }
    }

    internal static void ClearRestraintServices(Chara worker)
    {
        int value = worker.GetInt(RestrainedKey);
        if (value != 0 && (value & 0x60) != 0)
        {
            worker.SetInt(RestrainedKey, value & ~0x60);
        }
    }

    internal static void RefreshEligibility(Chara worker)
    {
        if (BoardUid(worker) != 0 && worker._works != null
            && (BrothelBusinessRules.GetCurrentPlayerBranch(worker) == null
                || !BrothelBusinessRules.HasBrothelWork(worker)))
        {
            SetBoard(worker, 0);
        }
        if (!worker.isRestrained)
        {
            ClearRestraintServices(worker);
        }
    }
}

[HarmonyPatch(typeof(Card), nameof(Card.TryUnrestrain))]
internal static class BrothelReleaseSettingsPatch
{
    private static void Prefix(Card __instance, out bool __state) => __state = __instance.isRestrained;

    private static void Postfix(Card __instance, bool __state)
    {
        if (__state && !__instance.isRestrained && __instance.Chara is Chara worker)
        {
            BrothelWorkerSettings.ClearRestraintServices(worker);
        }
    }
}

[HarmonyPatch(typeof(TraitShackle), nameof(TraitShackle.Restrain))]
internal static class BrothelRestrainSettingsPatch
{
    private static void Postfix(Card tc)
    {
        if (tc.Chara is Chara worker && BrothelRestraints.IsWorking(worker))
        {
            BrothelWorkerSettings.InitializeRestraint(worker, BrothelRestraints.GetDevice(worker));
        }
    }
}

[HarmonyPatch(typeof(FactionBranch), nameof(FactionBranch.RemoveMemeber))]
internal static class BrothelRemoveAssignmentPatch
{
    private static void Postfix(Chara c) => BrothelWorkerSettings.SetBoard(c, 0);
}
