using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

internal static class BrothelWorkUI
{
    internal static readonly BrothelText AssignLabel = new("指派居民", "Assign residents", "住民を割り当てる");
    internal static readonly BrothelText ServicesLabel = new("服务项目", "Services", "サービス項目");
    private static readonly BrothelText AssignedLabel = new("已指派", "Assigned", "割り当て済み");
    private static readonly BrothelText CandidateLabel = new("候补", "Candidates", "候補");
    private static readonly BrothelText AutoLabel = new("自动", "Automatic", "自動");
    private static readonly BrothelText OtherLabel = new("已指派至其他立牌", "Assigned to another sign", "別の立札に割り当て済み");
    private static readonly BrothelText MissingLabel = new("原立牌失效", "Assigned sign unavailable", "割り当て先の立札が無効");
    private static readonly BrothelText RestrainedLabel = new("拘束中", "Restrained", "拘束中");
    private static readonly BrothelText StaleLabel = new("指派目标已变化，本次调整未保存。", "Assignments changed. Your edits were discarded.", "割り当て先が変更されたため、今回の変更は保存されませんでした。");

    internal static void OpenAssignments(Thing board)
    {
        if (!BrothelRestraints.IsAtPlayerHome() || !BrothelArea.IsBoard(board) || !board.pos.IsPublicSpace())
        {
            return;
        }

        Point origin = board.pos.Copy();
        var workers = EClass._map.charas.Where(BrothelArea.CanAssign).ToList();
        var original = workers.ToDictionary(worker => worker, BrothelWorkerSettings.BoardUid);
        var candidates = new AssignmentList
        {
            BoardUid = board.uid,
            charas = workers.Where(worker => original[worker] != board.uid).ToList()
        };
        var assigned = new AssignmentList
        {
            charas = workers.Where(worker => original[worker] == board.uid).ToList()
        };
        LayerPeople layer = LayerPeople.Create(LayerPeople.Mode.Party);
        layer.idLayer = "BrothelBusinessAssignments";
        layer.search.gameObject.SetActive(false);
        layer.search = null;
        layer.multi.AddOwner(0, candidates);
        layer.multi.AddOwner(1, assigned);
        EClass.ui.AddLayer(layer);
        layer.onKill.AddListener(() => ApplyAssignments(board, origin, original, assigned.charas));
    }

    private static void ApplyAssignments(Thing board, Point origin, Dictionary<Chara, int> original,
        List<Chara> assigned)
    {
        var changes = original.Where(pair => (pair.Value == board.uid) != assigned.Contains(pair.Key)).ToArray();
        if (changes.Length == 0)
        {
            return;
        }
        if (!BrothelRestraints.IsAtPlayerHome() || !BrothelArea.IsBoard(board) || !board.pos.IsPublicSpace()
            || !board.pos.Equals(origin.x, origin.z)
            || changes.Any(pair => !BrothelArea.CanAssign(pair.Key) || BrothelWorkerSettings.BoardUid(pair.Key) != pair.Value))
        {
            Msg.SayRaw(StaleLabel.Value);
            if (BrothelRestraints.IsAtPlayerHome() && BrothelArea.IsBoard(board))
            {
                EClass.core.actionsNextFrame.Add(() => OpenAssignments(board));
            }
            return;
        }

        var written = new List<KeyValuePair<Chara, int>>();
        try
        {
            foreach (var pair in changes)
            {
                written.Add(pair);
                BrothelWorkerSettings.SetBoard(pair.Key, assigned.Contains(pair.Key) ? board.uid : 0);
            }
        }
        catch (Exception exception)
        {
            foreach (var pair in written)
            {
                BrothelWorkerSettings.SetBoard(pair.Key, pair.Value);
            }
            BrothelBusinessRules.LogError("Could not save the resident assignments.", exception);
            return;
        }

        foreach (var pair in changes)
        {
            AIWork_Whore.ClearGuest(pair.Key);
            BrothelWorkDispatch.AssignmentChanged(pair.Key);
        }
    }

    private sealed class AssignmentList : ListPeopleEmbark
    {
        internal int BoardUid;
        public override string TextHeader => main ? CandidateLabel.Value : AssignedLabel.Value;
        public override string IdTitle => nameof(ListPeopleParty);

        public override void OnInstantiate(Chara worker, ItemGeneral item)
        {
            string state = main ? CandidateState(worker) : "";
            if (worker.isRestrained)
            {
                state = main ? state + " · " + RestrainedLabel.Value : RestrainedLabel.Value;
            }

            int column = main ? 240 : 222;
            item.SetSubText(state, column);
            var label = item.button1.subText;
            label.rectTransform.offsetMax = new Vector2(-4, 0);
            if (state.Length == 0)
            {
                item.button1.mainText.rectTransform.sizeDelta = new Vector2(248, 20);
            }
            BrothelLedgerUI.FitLine(item.button1.mainText);
            BrothelLedgerUI.FitLine(label);

            var favorite = item.AddSubButton(EClass.core.refs.icons.fav, () =>
            {
                SE.ClickGeneral();
                worker.isFav = !worker.isFav;
                RefreshAll();
            }, id: "fav");
            favorite.icon.SetAlpha(worker.isFav ? 1f : 0.3f);
            favorite.icon.SetNativeSize();
        }

        private string CandidateState(Chara worker)
        {
            int uid = BrothelWorkerSettings.BoardUid(worker);
            if (uid == 0 || uid == BoardUid)
            {
                return AutoLabel.Value;
            }
            return BrothelArea.Boards().Any(board => board.uid == uid) ? OtherLabel.Value : MissingLabel.Value;
        }

        public override void OnRefreshMenu()
        {
            // Both windows close the same layer. No separate confirmation menu is needed.
        }
    }

    internal static bool CanConfigure(Chara worker)
    {
        return BrothelArea.WorkBoards(worker).Any(board =>
            BrothelArea.Contains(BrothelArea.Points((TraitSpotBrothel)board.trait), worker.pos));
    }

    internal static void OpenServices(Chara worker)
    {
        if (!CanConfigure(worker))
        {
            return;
        }
        TraitShackle device = BrothelRestraints.GetDevice(worker);
        BrothelWorkerSettings.InitializeRestraint(worker, device);
        var menu = EClass.ui.CreateContextMenuInteraction();
        var grid = menu.AddGridLayout("Context_LayoutDistribution");
        foreach (var service in BrothelServices.Legal(device))
        {
            var toggle = menu.AddToggle(service.Name.Value, false, enabled =>
            {
                if (!CanConfigure(worker) || BrothelRestraints.GetDevice(worker) != device)
                {
                    menu.Hide();
                    return;
                }
                int mask = BrothelWorkerSettings.GetMask(worker, device);
                BrothelWorkerSettings.SetMask(worker, device, enabled ? mask | service.Bit : mask & ~service.Bit);
                SE.ClickOk();
            });
            toggle.transform.SetParent(grid.transform, false);
            toggle.toggle.SetIsOnWithoutNotify((BrothelWorkerSettings.GetMask(worker, device) & service.Bit) != 0);
        }
        menu.Show();
    }
}

[HarmonyPatch(typeof(GoalWork), nameof(GoalWork.FindWork))]
internal static class BrothelAssignedWorkPatch
{
    private static bool Prefix(GoalWork __instance, Chara c, bool setAI, ref bool __result)
    {
        if (__instance.IsHobby || !BrothelArea.CanAssign(c) || c.isRestrained || BrothelWorkerSettings.BoardUid(c) == 0)
        {
            return true;
        }
        Hobby work = c.ListWorks().FirstOrDefault(item => item.id == BrothelBusinessRules.WorkId);
        __instance.owner = c;
        if (work == null || !__instance.TryWork(null, work, setAI))
        {
            return true;
        }
        __result = true;
        return false;
    }
}

internal static class BrothelWorkDispatch
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Chara, object> Pending = new();

    internal static void AssignmentChanged(Chara worker)
    {
        Pending.Remove(worker);
        if (BrothelWorkerSettings.BoardUid(worker) == 0)
        {
            return;
        }
        Pending.Add(worker, new object());
        if (worker.ai?.Current?.IsIdle == true || worker.ai is AIWork_Whore)
        {
            TryDispatch(worker);
        }
    }

    internal static void TryDispatch(Chara worker)
    {
        if (!Pending.TryGetValue(worker, out _) || !BrothelArea.CanAssign(worker) || worker.isRestrained
            || worker.IsInCombat || worker.IsDeadOrSleeping || worker.noMove
            || BrothelServiceSessions.HasStartedService(worker) || EClass._zone.isSimulating)
        {
            return;
        }

        Thing board = BrothelArea.WorkBoards(worker).FirstOrDefault();
        if (board == null)
        {
            return;
        }
        Point destination = BrothelArea.Points((TraitSpotBrothel)board.trait)
            .Where(point => !point.HasChara && BrothelArea.IsReachable(worker, point))
            .OrderBy(point => point.Distance(worker.pos))
            .FirstOrDefault();
        if (destination != null)
        {
            int assigned = BrothelWorkerSettings.BoardUid(worker);
            Point origin = board.pos.Copy();
            worker.SetAI(new AI_Goto(destination, 0)
            {
                isFail = () =>
                {
                    if (worker.pos.Equals(destination.x, destination.z))
                    {
                        Pending.Remove(worker);
                    }
                    return BrothelWorkerSettings.BoardUid(worker) != assigned
                        || !BrothelArea.WorkBoards(worker).Contains(board) || !board.pos.Equals(origin.x, origin.z);
                }
            });
        }
    }
}

[HarmonyPatch(typeof(Chara), nameof(Chara.ChooseNewGoal))]
internal static class BrothelPendingDispatchPatch
{
    private static void Postfix(Chara __instance)
    {
        BrothelWorkerSettings.RefreshEligibility(__instance);
        if (__instance.ai?.Current?.IsIdle == true || __instance.ai is AIWork_Whore)
        {
            BrothelWorkDispatch.TryDispatch(__instance);
        }
    }
}

[HarmonyPatch(typeof(ActPlan), nameof(ActPlan._Update))]
internal static class BrothelServiceMenuPatch
{
    private static void Postfix(ActPlan __instance, PointTarget target)
    {
        Chara pc = EClass.pc;
        if ((__instance.input != ActInput.AllAction && __instance.input != ActInput.LeftMouse)
            || !target.isValid || !__instance.pos.IsValid || __instance.pos.IsHidden
            || pc == null || pc.isDead || EClass.ui.IsDragging)
        {
            return;
        }

        var entries = __instance.list;
        // Vanilla stores the resident in the practice AI, leaving the plan item's tc empty.
        foreach (var entry in entries)
        {
            if (entry.act is AI_PracticeDummy practice && practice.target is Chara resident
                && BrothelRestraints.IsWorking(resident))
            {
                entry.tc = resident;
                entry.act = new DynamicAct(BrothelWorkUI.ServicesLabel.Value, () => Open(resident, true))
                {
                    dist = 2,
                    localAct = true,
                    canRepeat = () => false
                };
            }
        }

        if (__instance.input != ActInput.AllAction || pc.isBlind)
        {
            return;
        }

        foreach (Chara worker in __instance.pos.ListCards().OfType<Chara>().Distinct())
        {
            if (pc.Dist(worker) > 2 || !pc.CanSee(worker) || !worker.isSynced || worker.IsHostile()
                || entries.Exists(entry => entry.tc == worker && entry.act.ID == BrothelWorkUI.ServicesLabel.Value)
                || !BrothelWorkUI.CanConfigure(worker))
            {
                continue;
            }

            if (__instance.TrySetAct(BrothelWorkUI.ServicesLabel.Value, () => Open(worker, false), worker, null, 2))
            {
                int added = entries.FindIndex(entry => entry.tc == worker && entry.act.ID == BrothelWorkUI.ServicesLabel.Value);
                if (added >= 20)
                {
                    var entry = entries[added];
                    entries.RemoveAt(added);
                    entries.Insert(19, entry);
                }
            }
        }
    }

    private static bool Open(Chara worker, bool requireRestraint)
    {
        Chara pc = EClass.pc;
        if (pc.Dist(worker) <= 2 && !pc.isBlind && pc.CanSee(worker) && !worker.IsHostile()
            && (!requireRestraint || worker.isRestrained))
        {
            BrothelWorkUI.OpenServices(worker);
        }
        return false;
    }
}

[HarmonyPatch]
internal static class BrothelWorkTooltipPatch
{
    private static MethodBase FindWriter()
    {
        return typeof(BaseListPeople).GetMethods(AccessTools.all).SingleOrDefault(method =>
        {
            var args = method.GetParameters();
            return method.Name.StartsWith("<WriteHobbies>g__AddText|", StringComparison.Ordinal)
                && method.IsStatic && args.Length == 4 && args[0].ParameterType == typeof(Hobby)
                && args[3].ParameterType.IsByRef;
        });
    }

    private static bool Prepare()
    {
        if (FindWriter() != null)
        {
            return true;
        }
        UnityEngine.Debug.LogWarning("[BrothelBusiness] Resident work tooltip writer was not found.");
        return false;
    }

    private static MethodBase TargetMethod() => FindWriter();

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var code = instructions.ToList();
        var closure = original.GetParameters()[3].ParameterType.GetElementType();
        var tooltip = closure.GetFields(AccessTools.all).SingleOrDefault(field => field.FieldType == typeof(UITooltip));
        var worker = closure.GetFields(AccessTools.all).SingleOrDefault(field => field.FieldType == typeof(Chara));
        var addTopic = AccessTools.Method(typeof(UINote), nameof(UINote.AddTopic),
            new[] { typeof(string), typeof(string), typeof(string) });
        var matches = Enumerable.Range(0, code.Count - 1).Where(i => code[i].Calls(addTopic)
            && code[i + 1].opcode == OpCodes.Pop).ToArray();
        if (tooltip == null || worker == null || matches.Length != 1)
        {
            UnityEngine.Debug.LogWarning("[BrothelBusiness] Could not locate the work heading in the resident tooltip.");
            return code;
        }

        code.InsertRange(matches[0] + 2, new[]
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_3),
            new CodeInstruction(OpCodes.Ldfld, tooltip),
            new CodeInstruction(OpCodes.Ldarg_3),
            new CodeInstruction(OpCodes.Ldfld, worker),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(BrothelWorkTooltipPatch), nameof(WriteDependency)))
        });
        return code;
    }

    private static void WriteDependency(Hobby hobby, UITooltip tooltip, Chara worker)
    {
        if (hobby.id == BrothelBusinessRules.WorkId
            && EClass.sources.things.map.TryGetValue("nyaa_thing_brothel_sign", out var sign))
        {
            bool found = BrothelArea.WorkBoards(worker).Any();
            string name = sign.GetName().ToTitleCase().TagColor(found ? FontColor.Good : FontColor.Warning);
            tooltip.note.AddText("NoteText_small", "・ " + "workDestTrait".lang(name));
        }
    }
}
