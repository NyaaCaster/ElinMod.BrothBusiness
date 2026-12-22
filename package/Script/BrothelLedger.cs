internal static class BrothelLedger
{
    internal const string Id = "nyaa_thing_brothel_ledger";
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
