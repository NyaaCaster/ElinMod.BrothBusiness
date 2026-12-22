using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;

internal static class BrothelArea
{
    internal static bool IsBoard(Thing board)
    {
        return board != null && board.id == "nyaa_thing_brothel_sign" && board.ExistsOnMap && board.IsInstalled
            && board.trait is TraitSpotBrothel;
    }

    internal static IEnumerable<Thing> Boards()
    {
        return EClass._map.things.Where(IsBoard);
    }

    internal static bool CanAssign(Chara worker)
    {
        return BrothelRestraints.IsAtPlayerHome() && worker != null && worker.IsAliveInCurrentZone
            && !worker.IsPC && !worker.IsPCParty && !worker.bio.IsUnderAge(worker)
            && BrothelBusinessRules.GetCurrentPlayerBranch(worker) == BrothelBusinessRules.ActivePlayerBranch
            && BrothelBusinessRules.HasBrothelWork(worker);
    }

    internal static IEnumerable<Thing> WorkBoards(Chara worker, BaseArea within = null)
    {
        if (!BrothelRestraints.IsAtPlayerHome() || worker == null || !worker.IsAliveInCurrentZone)
        {
            yield break;
        }

        if (worker.isRestrained)
        {
            if (BrothelRestraints.GetDevice(worker) == null
                || BrothelBusinessRules.GetCurrentPlayerBranch(worker) != BrothelBusinessRules.ActivePlayerBranch)
            {
                yield break;
            }
            foreach (Thing board in Boards())
            {
                if ((within == null || board.pos.HasRoomOrArea(within))
                    && Contains(Points((TraitSpotBrothel)board.trait), worker.pos))
                {
                    yield return board;
                }
            }
            yield break;
        }

        if (!CanAssign(worker))
        {
            yield break;
        }
        int assigned = BrothelWorkerSettings.BoardUid(worker);
        foreach (Thing board in Boards())
        {
            if ((assigned == 0 || board.uid == assigned) && board.pos.IsPublicSpace()
                && (within == null || board.pos.HasRoomOrArea(within))
                && Points((TraitSpotBrothel)board.trait).Any(point => worker.HasAccess(point)))
            {
                yield return board;
            }
        }
    }

    internal static List<Point> Points(TraitSpotBrothel spot)
    {
        Point origin = spot.owner.pos;
        Room room = origin.cell.room;
        return spot.ListPoints(origin, onlyPassable: true, allowChara: true)
            .Where(point => point != null && !point.Equals(origin.x, origin.z)
                && point.cell.HasFloor && !point.cell.HasBlock && !point.cell.blocked
                && (room == null || point.cell.room == room))
            .Select(point => point.Copy())
            .ToList();
    }

    internal static bool Contains(List<Point> points, Point position)
    {
        return position != null && points.Any(point => point.Equals(position.x, position.z));
    }

    internal static bool IsReachable(Chara chara, Point point)
    {
        return chara.HasAccess(point) && (chara.pos.Equals(point.x, point.z)
            || EClass.core.pathManager.RequestPathImmediate(chara.pos, point, chara).HasPath);
    }
}

internal static class BrothelRestraints
{
    internal static bool IsAtPlayerHome()
    {
        return BrothelBusinessRules.ActivePlayerBranch != null;
    }

    internal static TraitShackle GetDevice(Chara worker)
    {
        if (worker == null || !worker.isRestrained || !worker.IsAliveInCurrentZone
            || !worker.IsPCFaction || worker.IsPC || worker.IsPCParty || worker.IsMultisize
            || worker.host != null || worker.bio.IsUnderAge(worker) || !IsAtPlayerHome()
            || BrothelBusinessRules.GetCurrentPlayerBranch(worker) != BrothelBusinessRules.ActivePlayerBranch)
        {
            return null;
        }

        foreach (Thing device in worker.pos.Things)
        {
            if (device.IsInstalled && device.c_uidRefCard == worker.uid && device.trait is TraitShackle shackle
                && (device.id == "shackle" || device.id == "torture_cross" || device.id == "torture_horse"))
            {
                return shackle;
            }
        }
        return null;
    }

    internal static bool IsWorking(Chara worker)
    {
        return GetDevice(worker) != null
            && BrothelBusinessRules.GetCurrentPlayerBranch(worker) == BrothelBusinessRules.ActivePlayerBranch
            && BrothelArea.Boards().Any(board => BrothelArea.Contains(BrothelArea.Points((TraitSpotBrothel)board.trait), worker.pos));
    }

    internal static bool TrySetGoal(Chara worker)
    {
        TraitShackle device = GetDevice(worker);
        if (device == null)
        {
            return false;
        }

        if (IsWorking(worker))
        {
            BrothelWorkerSettings.InitializeRestraint(worker, device);
            worker.SetAI(new BrothelRestrainedAction(device));
            return true;
        }

        if (device.AllowTraining)
        {
            worker.SetAI(new AI_Torture { shackle = device });
            return true;
        }

        return false;
    }
}

[HarmonyPatch(typeof(Chara), nameof(Chara.SetAI))]
internal static class BrothelRestraintAssignmentPatch
{
    private static void Prefix(Chara __instance, ref AIAct g)
    {
        if (g is AI_Torture training && EClass.player?.simulatingZone == false
            && BrothelRestraints.GetDevice(__instance) == training.shackle && BrothelRestraints.IsWorking(__instance))
        {
            g = new BrothelRestrainedAction(training.shackle);
        }
    }
}

[HarmonyPatch(typeof(Chara), nameof(Chara.Tick))]
internal static class BrothelRestraintRefreshPatch
{
    private static void Prefix(Chara __instance)
    {
        if (EClass.player?.simulatingZone != false)
        {
            return;
        }

        if (__instance.ai is BrothelRestrainedAction action)
        {
            if (!action.CanContinue(__instance))
            {
                action.Cancel();
                __instance.ChooseNewGoal();
            }
        }
        else if (__instance.isRestrained && BrothelRestraints.IsWorking(__instance))
        {
            TraitShackle device = BrothelRestraints.GetDevice(__instance);
            BrothelWorkerSettings.InitializeRestraint(__instance, device);
            __instance.SetAI(new BrothelRestrainedAction(device));
        }
    }
}

[HarmonyPatch(typeof(Chara), nameof(Chara.ChooseNewGoal))]
internal static class BrothelGoalPatch
{
    private static bool Prefix(Chara __instance)
    {
        return EClass.player?.simulatingZone != false || !BrothelRestraints.TrySetGoal(__instance);
    }

    private static void Postfix(Chara __instance)
    {
        if (EClass.player?.simulatingZone == false && BrothelRestraints.IsAtPlayerHome()
            && __instance.ai is GoalIdle)
        {
            BrothelVisitAction.TryAssign(__instance);
        }
    }
}

internal sealed class BrothelRestrainedAction : AIAct
{
    private readonly TraitShackle device;

    internal BrothelRestrainedAction(TraitShackle device)
    {
        this.device = device;
    }

    public override bool CancelWhenDamaged => false;

    internal bool CanContinue(Chara worker)
    {
        return BrothelRestraints.GetDevice(worker) == device && BrothelRestraints.IsWorking(worker);
    }

    public override IEnumerable<Status> Run()
    {
        yield return Do(new Progress_Custom
        {
            canProgress = () => CanContinue(owner),
            onProgress = progress =>
            {
                if (progress.progress % 8 == 0)
                {
                    owner.PlayAnime(device.animeId);
                }
            },
            cancelWhenDamaged = false
        }.SetDuration(10000));
        yield return Restart();
    }
}

internal sealed class BrothelVisitAction : AIAct
{
    private static readonly ConditionalWeakTable<Chara, VisitSchedule> Schedules = new();
    private readonly BrothelServiceAction service;
    private readonly Point destination;

    private BrothelVisitAction(BrothelServiceAction service, Point destination)
    {
        this.service = service;
        this.destination = destination;
    }

    internal static void TryAssign(Chara guest)
    {
        if (!BrothelServiceSessions.CanSelectGuest(guest, newlyIdle: true))
        {
            return;
        }

        VisitSchedule schedule = Schedules.GetOrCreateValue(guest);
        if (DateTime.UtcNow < schedule.NextScan)
        {
            return;
        }

        schedule.NextScan = DateTime.UtcNow.AddSeconds(20);
        var areas = BrothelArea.Boards().OrderBy(board => board.uid)
            .Select(board => new { Board = board, Points = BrothelArea.Points((TraitSpotBrothel)board.trait) })
            .Where(area => BrothelArea.Contains(area.Points, guest.pos))
            .ToList();
        if (areas.Count == 0)
        {
            return;
        }

        foreach (Chara worker in EClass._map.charas.Where(chara => chara.isRestrained)
            .OrderBy(chara => chara.Dist(guest)).ThenBy(chara => chara.uid))
        {
            TraitShackle device = BrothelRestraints.GetDevice(worker);
            if (device == null || worker.IsInCombat || worker.IsDeadOrSleeping
                || guest.IsHostile(worker) || BrothelServiceSessions.IsWorkerReserved(worker))
            {
                continue;
            }

            if (!BrothelServices.Available(worker, device).Any())
            {
                continue;
            }

            foreach (var area in areas)
            {
                if (!BrothelArea.Contains(area.Points, worker.pos))
                {
                    continue;
                }

                Point destination = area.Points.Where(point => point.Distance(worker.pos) <= 1
                        && (!point.HasChara || point.Equals(guest.pos.x, guest.pos.z)))
                    .OrderBy(point => point.Distance(guest.pos))
                    .FirstOrDefault(point => BrothelArea.IsReachable(guest, point));
                if (destination == null)
                {
                    continue;
                }

                var service = new BrothelServiceAction
                {
                    owner = guest,
                    target = worker,
                    variation = AI_Fuck.Variation.Normal,
                    sell = false
                };
                if (BrothelServiceSessions.Register(service, worker, guest, area.Board, device))
                {
                    guest.SetAI(new BrothelVisitAction(service, destination));
                    return;
                }
            }
        }
    }

    public override IEnumerable<Status> Run()
    {
        if (!BrothelServiceSessions.TryGet(service, out var session))
        {
            yield return Cancel();
            yield break;
        }

        // A path may briefly pass outside the designated room. Verify the destination on arrival.
        isFail = () => !session.Completed && !session.IsValid(requireGuestInArea: false);
        yield return DoGoto(destination, _onChildFail: Cancel);
        if (!owner.pos.Equals(destination.x, destination.z) || !session.IsValid(requireAdjacent: true))
        {
            yield return Cancel();
            yield break;
        }

        yield return Do(service);
    }

    public override void OnReset()
    {
        BrothelServiceSessions.Release(service);
        if (service.progress > 0)
        {
            Schedules.GetOrCreateValue(owner).NextScan = DateTime.UtcNow.AddSeconds(20);
        }
        base.OnReset();
    }

    private sealed class VisitSchedule
    {
        internal DateTime NextScan;
    }
}

[HarmonyPatch(typeof(Card), nameof(Card.ApplyTrait))]
internal static class BrothelShackleTraitPatch
{
    private static void Postfix(Card __instance)
    {
        if (__instance.id == "shackle" && !(__instance.trait is TraitShackle))
        {
            var trait = new TraitShackle();
            trait.SetOwner(__instance);
            __instance.trait = trait;
        }
    }
}
