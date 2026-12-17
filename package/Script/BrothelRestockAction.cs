using System.Collections.Generic;
using System.Linq;

internal sealed class BrothelRestockAction : AIAct
{
    private readonly Thing board;
    private readonly int assignedUid;

    internal BrothelRestockAction(Thing board, int assignedUid)
    {
        this.board = board;
        this.assignedUid = assignedUid;
    }

    internal static bool CanRestock(Chara worker)
    {
        return worker != null && !worker.isRestrained && worker.IsAliveInCurrentZone
            && !worker.IsInCombat && !worker.bio.IsUnderAge(worker) && !worker.IsPCParty
            && BrothelRestraints.IsAtPlayerHome()
            && BrothelBusinessRules.GetCurrentPlayerBranch(worker) == BrothelBusinessRules.ActivePlayerBranch
            && BrothelBusinessRules.HasBrothelWork(worker);
    }

    public override IEnumerable<Status> Run()
    {
        if (!BrothelArea.IsBoard(board))
        {
            yield break;
        }

        Point origin = board.pos.Copy();
        isFail = () => !CanRestock(owner) || !BrothelArea.IsBoard(board)
            || BrothelWorkerSettings.BoardUid(owner) != assignedUid
            || !BrothelArea.WorkBoards(owner).Contains(board)
            || !board.pos.Equals(origin.x, origin.z);

        foreach (string id in new[] { BrothelSupplies.CondomId, BrothelSupplies.PillId })
        {
            var tried = new HashSet<Thing>();
            for (int attempt = 0; attempt < 2 && !BrothelSupplies.Has(owner, id); attempt++)
            {
                Thing container = EClass._map.props.installed.containers.FirstOrDefault(item =>
                    IsUsable(item) && !tried.Contains(item) && item.things.Any(stack => BrothelSupplies.Matches(stack, id)));
                if (container == null)
                {
                    break;
                }

                Thing stack = container.things.First(item => BrothelSupplies.Matches(item, id));
                tried.Add(container);
                yield return DoGoto(container.pos, 1, _onChildFail: KeepRunning);
                if (isFail())
                {
                    yield return Cancel();
                    yield break;
                }

                if (!IsUsable(container) || owner.Dist(container) > 1 || stack.parent != container
                    || !BrothelSupplies.Matches(stack, id) || BrothelSupplies.Has(owner, id))
                {
                    continue;
                }

                if (!owner.things.GetDest(stack, true).IsValid)
                {
                    yield break;
                }

                owner.Pick(stack);
                break;
            }
        }
    }

    private static bool IsUsable(Thing container)
    {
        return container.ExistsOnMap && container.IsInstalled && container.IsSharedContainer;
    }
}
