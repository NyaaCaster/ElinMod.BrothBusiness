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

public sealed class AIWork_Whore : AIWork
{
    private static readonly ConditionalWeakTable<Chara, ScanState> ScanStates = new();
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(20);

    private List<Point> workPoints = new();
    private List<Point> serviceAreaPoints = new();
    private Chara selectedGuest;

    public override int destDist => 0;

    public override void SetDestPos()
    {
        selectedGuest = null;
        destPos = null;
        serviceAreaPoints.Clear();
        workPoints.Clear();
        FactionBranch branch = BrothelBusinessRules.GetCurrentPlayerBranch(owner);
        if (branch == null || branch.owner != EClass._zone || !owner.IsAliveInCurrentZone
            || owner.bio.IsUnderAge(owner))
        {
            return;
        }

        destThing = EClass._map.FindThing(sourceWork.workTag, owner);

        if (destThing == null || !destThing.ExistsOnMap || !destThing.IsInstalled || !(destThing.trait is TraitSpotBrothel spot))
        {
            return;
        }

        Point boardPosition = destThing.pos.Copy();
        Room boardRoom = boardPosition.cell.room;
        serviceAreaPoints = spot.ListPoints(boardPosition, onlyPassable: true, allowChara: true)
            .Where(point => point != null
                && point.cell.HasFloor
                && !point.cell.HasBlock
                && !point.cell.blocked
                && (boardRoom == null || point.cell.room == boardRoom)
                && !point.Equals(boardPosition.x, boardPosition.z)
                && owner.HasAccess(point))
            .Select(point => point.Copy())
            .ToList();
        workPoints = serviceAreaPoints
            .Where(point => !point.HasChara || point.Equals(owner.pos.x, owner.pos.z))
            .ToList();

        if (workPoints.Count == 0)
        {
            return;
        }

        selectedGuest = FindGuest();
        if (selectedGuest != null)
        {
            destPos = workPoints.Where(point => point.Distance(selectedGuest.pos) <= 1)
                .OrderBy(point => point.Distance(owner.pos)).FirstOrDefault(IsReachable)?.Copy();
            return;
        }

        int start = UnityEngine.Random.Range(0, workPoints.Count);
        for (int offset = 0; offset < workPoints.Count; offset++)
        {
            Point candidate = workPoints[(start + offset) % workPoints.Count];
            if (IsReachable(candidate))
            {
                destPos = candidate.Copy();
                break;
            }
        }
    }

    public override AIAct GetWork(Point p)
    {
        if (selectedGuest == null
            || destThing == null || !destThing.ExistsOnMap || !destThing.IsInstalled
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
        BrothelServiceSessions.Register(session, owner, selectedGuest, destThing);
        return session;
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
        if (guest == null
            || guest == owner
            || guest.memberType != FactionMemberType.Guest
            || !guest.IsAliveInCurrentZone
            || guest.IsDeadOrSleeping
            || guest.bio.IsUnderAge(guest)
            || guest.IsPC
            || guest.IsPCParty
            || IsPlayerHomeResident(guest)
            || guest.IsInCombat
            || guest.IsHostile(owner)
            || guest.IsHostile(EClass.pc)
            || BrothelServiceSessions.IsReserved(guest)
            || guest.ai?.Current?.IsIdle != true)
        {
            return false;
        }

        return guest.pos != null
            && serviceAreaPoints.Any(point => point.Equals(guest.pos.x, guest.pos.z))
            && workPoints.Any(point => point.Distance(guest.pos) <= 1);
    }

    private static bool IsPlayerHomeResident(Chara guest)
    {
        FactionBranch homeBranch = EClass.pc == null ? null : EClass.pc.homeBranch;
        return homeBranch != null && homeBranch.members.Contains(guest);
    }

    private sealed class ScanState
    {
        public DateTime NextScan;
        public Chara Guest;
    }
}

internal static class BrothelServiceSessions
{
    private static readonly ConditionalWeakTable<AI_Fuck, ServiceSession> Sessions = new();
    private static readonly ConditionalWeakTable<Chara, WeakReference<AI_Fuck>> Reservations = new();

    [ThreadStatic]
    private static ServiceSession current;

    public static ServiceSession Current
    {
        get => current;
        set => current = value;
    }

    public static void Register(AI_Fuck action, Chara worker, Chara guest, Thing board)
    {
        Sessions.Add(action, new ServiceSession(worker, guest, board));
        Reservations.Remove(guest);
        Reservations.Add(guest, new WeakReference<AI_Fuck>(action));
    }

    public static bool IsReserved(Chara guest)
    {
        return Reservations.TryGetValue(guest, out WeakReference<AI_Fuck> reference)
            && reference.TryGetTarget(out AI_Fuck action)
            && Sessions.TryGetValue(action, out ServiceSession session)
            && !session.Completed;
    }

    public static void Release(AI_Fuck action)
    {
        if (Sessions.TryGetValue(action, out ServiceSession session))
        {
            session.Completed = true;
            if (Reservations.TryGetValue(session.Guest, out WeakReference<AI_Fuck> reference)
                && reference.TryGetTarget(out AI_Fuck reserved) && reserved == action)
            {
                Reservations.Remove(session.Guest);
            }
        }
    }

    public static bool TryGet(AI_Fuck action, out ServiceSession session)
    {
        return Sessions.TryGetValue(action, out session);
    }

    internal sealed class ServiceSession
    {
        public ServiceSession(Chara worker, Chara guest, Thing board)
        {
            Worker = worker;
            Guest = guest;
            Board = board;
            BoardPosition = board.pos.Copy();
        }

        public Chara Worker { get; }
        public Chara Guest { get; }
        public Thing Board { get; }
        public Point BoardPosition { get; }
        public bool Completed { get; set; }
        public bool Finishing { get; set; }
        public int PriceLimit { get; set; }

        public bool IsValid()
        {
            FactionBranch branch = BrothelBusinessRules.GetCurrentPlayerBranch(Worker);
            if (Completed || branch == null || branch.owner != EClass._zone
                || !Worker.IsAliveInCurrentZone || !Guest.IsAliveInCurrentZone
                || Worker.bio.IsUnderAge(Worker) || Guest.bio.IsUnderAge(Guest)
                || Guest.memberType != FactionMemberType.Guest
                || Guest.IsPC || Guest.IsPCParty || branch.members.Contains(Guest)
                || Guest.IsHostile(Worker) || Guest.IsHostile(EClass.pc)
                || Board == null || !Board.ExistsOnMap || !Board.IsInstalled
                || !Board.pos.Equals(BoardPosition.x, BoardPosition.z)
                || !(Board.trait is TraitSpotBrothel spot))
            {
                return false;
            }

            Room room = Board.pos.cell.room;
            List<Point> points = spot.ListPoints(Board.pos, onlyPassable: true, allowChara: true);
            return Contains(points, Worker.pos, room) && Contains(points, Guest.pos, room);
        }

        private bool Contains(List<Point> points, Point position, Room room)
        {
            return position != null && !position.Equals(BoardPosition.x, BoardPosition.z)
                && position.cell.HasFloor && !position.cell.HasBlock && !position.cell.blocked
                && (room == null || position.cell.room == room) && Worker.HasAccess(position)
                && points.Any(point => point.Equals(position.x, position.z));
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
            using (IEnumerator<Status> steps = base.Run().GetEnumerator())
            {
                while (BrothelServiceSessions.TryGet(this, out BrothelServiceSessions.ServiceSession session)
                    && session.IsValid())
                {
                    if (!steps.MoveNext())
                    {
                        yield break;
                    }

                    yield return steps.Current;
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
