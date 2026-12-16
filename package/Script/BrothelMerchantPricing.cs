using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

[HarmonyPatch]
internal static class BrothelMerchantPricing
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        Type[] parameters = { typeof(Thing), typeof(int), typeof(bool) };
        yield return AccessTools.Method(typeof(ShopTransaction), nameof(ShopTransaction.GetPrice), parameters);
        yield return AccessTools.Method(typeof(ShopTransaction), nameof(ShopTransaction.Process), parameters);
    }

    private static bool IsCatherine(ShopTransaction transaction)
    {
        InvOwner trader = transaction.trader;
        return trader?.currency == CurrencyType.Money2
            && trader.Chara is Chara merchant && merchant.id == BrothelMerchant.CharacterId
            && merchant.trait is TraitBrothelBusiness;
    }

    private static int BuyPrice(Card card, CurrencyType currency, bool sell, PriceType priceType,
        Chara buyer, ShopTransaction transaction)
    {
        if (!sell && card is Thing book && IsCatherine(transaction))
        {
            foreach (var product in BrothelMerchant.Products)
            {
                if (product.Matches(book))
                {
                    return product.Price;
                }
            }
        }
        return card.GetPrice(currency, sell, priceType, buyer);
    }

    private static bool SameProduct(Card ledgerItem, Card current, ShopTransaction transaction)
    {
        if (ledgerItem.id != current.id)
        {
            return false;
        }
        if (IsCatherine(transaction))
        {
            if (current.id == "rp_random")
            {
                return ledgerItem.GetStr(53) == current.GetStr(53);
            }
            if (current.id == "book_plan")
            {
                return ledgerItem.refVal == current.refVal;
            }
        }
        return true;
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
        MethodBase original)
    {
        var code = instructions.ToList();
        var getPrice = AccessTools.Method(typeof(Card), nameof(Card.GetPrice),
            new[] { typeof(CurrencyType), typeof(bool), typeof(PriceType), typeof(Chara) });
        var equality = AccessTools.Method(typeof(string), "op_Equality");
        var id = AccessTools.Field(typeof(Card), nameof(Card.id));

        // Both vanilla methods load the constant sell argument five instructions before the call.
        var buyCalls = Enumerable.Range(5, code.Count - 5).Where(i =>
            code[i].Calls(getPrice) && code[i - 5].opcode == OpCodes.Ldc_I4_0).ToArray();
        var sellCalls = Enumerable.Range(5, code.Count - 5).Where(i =>
            code[i].Calls(getPrice) && code[i - 5].opcode == OpCodes.Ldc_I4_1).ToArray();
        var productChecks = Enumerable.Range(3, code.Count - 3).Where(i =>
            code[i].Calls(equality) && code[i - 1].LoadsField(id)
            && code[i - 2].opcode == OpCodes.Ldarg_1 && code[i - 3].LoadsField(id)).ToArray();
        if (buyCalls.Length != 1 || sellCalls.Length != 1 || productChecks.Length != 1)
        {
            throw new InvalidOperationException("Unexpected shop price or product comparison in " + original);
        }

        int compare = productChecks[0];
        // Leave both Card objects on the stack for the comparison, retaining branch metadata.
        code[compare - 3].opcode = OpCodes.Nop;
        code[compare - 3].operand = null;
        code[compare - 1].opcode = OpCodes.Nop;
        code[compare - 1].operand = null;
        InsertContextCall(code, compare, nameof(SameProduct));
        InsertContextCall(code, buyCalls[0], nameof(BuyPrice));
        return code;
    }

    private static void InsertContextCall(List<CodeInstruction> code, int index, string method)
    {
        code[index].opcode = OpCodes.Ldarg_0;
        code[index].operand = null;
        code.Insert(index + 1, new CodeInstruction(OpCodes.Call,
            AccessTools.Method(typeof(BrothelMerchantPricing), method)));
    }
}
