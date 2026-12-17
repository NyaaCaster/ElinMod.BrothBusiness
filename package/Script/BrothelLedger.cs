internal static class BrothelLedger
{
    internal const string Id = "990007";
}

public class TraitBookBrothelLedger : TraitBookRoster
{
    public override bool OnUse(Chara c)
    {
        if (EClass._zone?.IsPCFaction != true)
        {
            Msg.SayNothingHappen();
            return false;
        }

        BrothelLedgerUI.Open();
        return false;
    }
}
