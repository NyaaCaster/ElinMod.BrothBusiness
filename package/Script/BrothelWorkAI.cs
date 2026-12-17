using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(Hobby), nameof(Hobby.GetAI))]
internal static class BrothelHobbyGetAIPatch
{
    private static void Postfix(Hobby __instance, Chara c, ref AIWork __result)
    {
        if (__instance.id != BrothelBusinessRules.WorkId)
        {
            return;
        }

        __result = new AIWork_Whore
        {
            owner = c,
            sourceWork = __instance.source
        };
    }
}

[HarmonyPatch(typeof(AIWork), nameof(AIWork.SetDestination))]
internal static class BrothelWorkDestinationPatch
{
    private static bool Prefix(AIWork __instance, ref bool __result)
    {
        if (__instance is not AIWork_Whore || __instance.sourceWork.id != BrothelBusinessRules.WorkId)
        {
            return true;
        }

        __instance.destThing = BrothelArea.WorkBoards(__instance.owner, __instance.destArea)
            .OrderBy(board => board.uid).FirstOrDefault();
        __result = __instance.destThing != null;
        return false;
    }
}

public sealed class AIWork_Whore : AIWork
{
    private static readonly ConditionalWeakTable<Chara, ScanState> ScanStates = new();
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(20);

    private List<Point> workPoints = new();
    private List<Point> serviceAreaPoints = new();
    private Chara selectedGuest;
    private int assignedUid;
    private Point boardOrigin;

    public override int destDist => 0;

    public override IEnumerable<Status> Run()
    {
        yield return DoIdle(100);
        if (owner.isRestrained)
        {
            yield return Cancel();
            yield break;
        }

        ChooseBoard();
        if (destThing == null)
        {
            yield return Cancel();
            yield break;
        }
        if (BrothelRestockAction.CanRestock(owner) && BrothelServices.Available(owner, null).Any())
        {
            yield return Do(new BrothelRestockAction(destThing, assignedUid), KeepRunning);
        }
        if (!BoardStillValid())
        {
            yield return Cancel();
            yield break;
        }

        SetDestPos();
        if (destPos != null)
        {
            yield return DoGoto(destPos, destDist);
        }

        owner.Talk("work_" + sourceWork.talk);
        yield return Do(GetWork(destPos ?? new Point(owner.pos)), KeepRunning);
        yield return Restart();
    }

    private bool CanWork()
    {
        return !owner.isRestrained && BrothelArea.CanAssign(owner) && !owner.IsInCombat
            && BrothelServices.Available(owner, null, affordable: true).Any();
    }

    internal static void ClearGuest(Chara worker) => ScanStates.Remove(worker);

    private void ChooseBoard()
    {
        var boards = BrothelArea.WorkBoards(owner, destArea).ToList();
        Thing board = boards.Count == 0 ? null : boards[UnityEngine.Random.Range(0, boards.Count)];
        int uid = BrothelWorkerSettings.BoardUid(owner);
        ScanState scan = ScanStates.GetOrCreateValue(owner);
        if (scan.Board != board || board != null && !board.pos.Equals(scan.Origin))
        {
            scan.Guest = null;
            scan.Board = board;
            scan.Origin = board?.pos.Copy();
        }
        destThing = board;
        assignedUid = uid;
        boardOrigin = board?.pos.Copy();
    }

    private bool BoardStillValid()
    {
        return boardOrigin != null && BrothelArea.IsBoard(destThing) && assignedUid == BrothelWorkerSettings.BoardUid(owner)
            && destThing.pos.Equals(boardOrigin.x, boardOrigin.z) && BrothelArea.WorkBoards(owner).Contains(destThing);
    }

    public override void SetDestPos()
    {
        selectedGuest = null;
        destPos = null;
        serviceAreaPoints.Clear();
        workPoints.Clear();
        if (boardOrigin == null)
        {
            ChooseBoard();
        }
        if (!BoardStillValid())
        {
            return;
        }

        var spot = (TraitSpotBrothel)destThing.trait;
        serviceAreaPoints = BrothelArea.Points(spot).Where(point => owner.HasAccess(point)).ToList();
        workPoints = serviceAreaPoints
            .Where(point => !point.HasChara || point.Equals(owner.pos.x, owner.pos.z))
            .ToList();

        if (workPoints.Count == 0)
        {
            return;
        }

        if (CanWork())
        {
            selectedGuest = FindGuest();
        }
        else
        {
            ScanStates.GetOrCreateValue(owner).Guest = null;
        }
        if (selectedGuest != null)
        {
            destPos = workPoints.Where(point => point.Distance(selectedGuest.pos) <= 1)
                .OrderBy(point => point.Distance(owner.pos)).FirstOrDefault(IsReachable)?.Copy();
            if (destPos != null)
            {
                return;
            }
            selectedGuest = null;
        }

        destPos = workPoints.OrderBy(point => point.Distance(owner.pos)).FirstOrDefault(IsReachable)?.Copy();
    }

    public override AIAct GetWork(Point p)
    {
        if (!CanWork() || selectedGuest == null
            || !BoardStillValid()
            || destPos == null || !owner.pos.Equals(destPos.x, destPos.z)
            || !serviceAreaPoints.Any(point => point.Equals(owner.pos.x, owner.pos.z))
            || owner.Dist(selectedGuest) > 1
            || !IsEligibleGuest(selectedGuest))
        {
            return new AI_Idle();
        }

        ScanState state = ScanStates.GetOrCreateValue(owner);
        state.Guest = null;
        state.NextScan = DateTime.UtcNow + ScanInterval;

        var session = new BrothelServiceAction
        {
            owner = owner,
            target = selectedGuest,
            variation = AI_Fuck.Variation.Normal,
            sell = true
        };
        return BrothelServiceSessions.Register(session, owner, selectedGuest, destThing) ? session : new AI_Idle();
    }

    private Chara FindGuest()
    {
        ScanState state = ScanStates.GetOrCreateValue(owner);
        DateTime now = DateTime.UtcNow;

        if (IsEligibleGuest(state.Guest))
        {
            return state.Guest;
        }

        if (now < state.NextScan)
        {
            return null;
        }

        state.NextScan = now + ScanInterval;
        List<Chara> guests = EClass._map.charas
            .Where(IsEligibleGuest)
            .ToList();

        state.Guest = guests.Count == 0
            ? null
            : guests[UnityEngine.Random.Range(0, guests.Count)];

        return state.Guest;
    }

    private bool IsReachable(Point point)
    {
        return owner.HasAccess(point)
            && (owner.pos.Equals(point.x, point.z)
                || EClass.core.pathManager.RequestPathImmediate(owner.pos, point, owner).HasPath);
    }

    private bool IsEligibleGuest(Chara guest)
    {
        if (!BrothelServiceSessions.CanSelectGuest(guest) || guest == owner || guest.IsHostile(owner))
        {
            return false;
        }

        return guest.pos != null
            && serviceAreaPoints.Any(point => point.Equals(guest.pos.x, guest.pos.z))
            && workPoints.Any(point => point.Distance(guest.pos) <= 1);
    }

    private sealed class ScanState
    {
        public Thing Board;
        public Point Origin;
        public DateTime NextScan;
        public Chara Guest;
    }
}

internal static class BrothelServiceSessions
{
    private static readonly ConditionalWeakTable<AI_Fuck, ServiceSession> Sessions = new();
    private static readonly ConditionalWeakTable<Chara, WeakReference<AI_Fuck>> Guests = new();
    private static readonly ConditionalWeakTable<Chara, WeakReference<AI_Fuck>> Workers = new();

    [ThreadStatic]
    private static ServiceSession current;

    public static ServiceSession Current
    {
        get => current;
        set => current = value;
    }

    internal static bool Register(AI_Fuck action, Chara worker, Chara guest, Thing board, TraitShackle restraint = null)
    {
        FactionBranch branch = BrothelBusinessRules.ActivePlayerBranch;
        if (branch == null || BrothelBusinessRules.GetCurrentPlayerBranch(worker) != branch
            || !IsEligibleGuest(guest, branch) || !BrothelArea.IsBoard(board)
            || IsReserved(guest) || IsWorkerReserved(worker))
        {
            return false;
        }

        Sessions.Add(action, new ServiceSession(worker, guest, board, restraint, branch));
        Guests.Remove(guest);
        Guests.Add(guest, new WeakReference<AI_Fuck>(action));
        Workers.Remove(worker);
        Workers.Add(worker, new WeakReference<AI_Fuck>(action));
        return true;
    }

    internal static bool IsReserved(Chara guest) => IsReserved(Guests, guest);

    internal static bool IsWorkerReserved(Chara worker) => IsReserved(Workers, worker);

    internal static bool HasStartedService(Chara worker)
    {
        return Workers.TryGetValue(worker, out var reference) && reference.TryGetTarget(out var action)
            && Sessions.TryGetValue(action, out var session) && session.Started && !session.Completed;
    }

    private static bool IsReserved(ConditionalWeakTable<Chara, WeakReference<AI_Fuck>> reservations, Chara chara)
    {
        return reservations.TryGetValue(chara, out var reference)
            && reference.TryGetTarget(out AI_Fuck action)
            && Sessions.TryGetValue(action, out var session)
            && !session.Completed;
    }

    internal static bool CanSelectGuest(Chara guest, bool newlyIdle = false)
    {
        return IsEligibleGuest(guest, BrothelBusinessRules.ActivePlayerBranch)
            && (newlyIdle || guest.ai?.Current?.IsIdle == true) && !IsReserved(guest);
    }

    private static bool IsEligibleGuest(Chara guest, FactionBranch branch)
    {
        return branch != null && guest != null && guest.IsAliveInCurrentZone
            && guest.memberType == FactionMemberType.Guest && !guest.IsPC && !guest.IsPCParty
            && !guest.bio.IsUnderAge(guest) && !branch.members.Contains(guest)
            && !guest.IsDeadOrSleeping && !guest.isRestrained && !guest.IsInCombat && !guest.IsHostile(EClass.pc);
    }

    internal static void Release(AI_Fuck action)
    {
        if (Sessions.TryGetValue(action, out var session) && !session.Completed)
        {
            session.Completed = true;
            Guests.Remove(session.Guest);
            Workers.Remove(session.Worker);
        }
    }

    internal static bool TryGet(AI_Fuck action, out ServiceSession session)
    {
        return Sessions.TryGetValue(action, out session);
    }

    internal sealed class ServiceSession
    {
        public ServiceSession(Chara worker, Chara guest, Thing board, TraitShackle restraint, FactionBranch branch)
        {
            Worker = worker;
            Guest = guest;
            Board = board;
            BoardPosition = board.pos.Copy();
            Branch = branch;
            Restraint = restraint;
            AssignedUid = BrothelWorkerSettings.BoardUid(worker);
        }

        public Chara Worker { get; }
        public Chara Guest { get; }
        public Thing Board { get; }
        public Point BoardPosition { get; }
        public FactionBranch Branch { get; }
        public TraitShackle Restraint { get; }
        internal int AssignedUid { get; }
        internal BrothelServices.Service Service { get; private set; }
        public int StaminaCost { get; private set; }
        public BrothelSupply Supply { get; private set; }
        public bool Started { get; private set; }
        public bool Completed { get; set; }
        public bool Finishing { get; set; }
        public int PriceLimit { get; set; }

        public bool IsValid(bool requireAdjacent = false, bool requireGuestInArea = true)
        {
            if (Completed || Branch != BrothelBusinessRules.ActivePlayerBranch
                || BrothelBusinessRules.GetCurrentPlayerBranch(Worker) != Branch
                || !Worker.IsAliveInCurrentZone || Worker.IsPCParty || Worker.IsInCombat
                || Worker.bio.IsUnderAge(Worker) || !IsEligibleGuest(Guest, Branch)
                || Guest.IsHostile(Worker) || !BrothelArea.IsBoard(Board)
                || !Board.pos.Equals(BoardPosition.x, BoardPosition.z))
            {
                return false;
            }

            if (Restraint == null
                ? Worker.isRestrained
                    || !BrothelBusinessRules.HasBrothelWork(Worker)
                    || !Started && BrothelWorkerSettings.BoardUid(Worker) != AssignedUid
                : BrothelRestraints.GetDevice(Worker) != Restraint)
            {
                return false;
            }

            var points = BrothelArea.Points((TraitSpotBrothel)Board.trait);
            return BrothelArea.Contains(points, Worker.pos)
                && (Restraint != null || Worker.HasAccess(Worker.pos) && Worker.HasAccess(Guest.pos))
                && (!requireGuestInArea || BrothelArea.Contains(points, Guest.pos))
                && (!requireAdjacent || Worker.Dist(Guest) <= 1);
        }

        public bool TryStart()
        {
            if (Started || !IsValid(requireAdjacent: true))
            {
                return false;
            }

            BrothelWorkerSettings.InitializeRestraint(Worker, Restraint);
            var choices = BrothelServices.Available(Worker, Restraint, affordable: true).ToArray();
            if (choices.Length == 0)
            {
                return false;
            }
            Service = choices[EClass.rnd(choices.Length)];
            StaminaCost = Service.Cost(Restraint);
            Started = true;
            try
            {
                Supply = BrothelSupplies.Consume(Worker);
                return true;
            }
            catch (Exception exception)
            {
                BrothelBusinessRules.LogError("Could not consume the service supply.", exception);
                return false;
            }
        }
    }
}

internal sealed class BrothelServiceAction : AI_Fuck
{
    public override void OnReset()
    {
        BrothelServiceSessions.Release(this);
        base.OnReset();
    }

    public override IEnumerable<Status> Run()
    {
        try
        {
            if (BrothelServiceSessions.TryGet(this, out var session) && session.TryStart())
            {
                using (IEnumerator<Status> steps = base.Run().GetEnumerator())
                {
                    while (session.IsValid())
                    {
                        if (!steps.MoveNext())
                        {
                            yield break;
                        }

                        yield return steps.Current;
                    }
                }
            }

            yield return Cancel();
        }
        finally
        {
            BrothelServiceSessions.Release(this);
        }
    }
}
