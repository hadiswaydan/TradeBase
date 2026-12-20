using TradeBase.Inventory.Domain.Balances;
using TradeBase.Inventory.Domain.Common;
using TradeBase.Inventory.Domain.Movements;
using TradeBase.Inventory.Domain.Transfers;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Inventory.UnitTests;

/// <summary>Shared building blocks so each test shows only what matters to it.</summary>
internal static class TestData
{
    /// <summary>A fixed point in time. Domain methods take <c>now</c> as a parameter (F3).</summary>
    public static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    public static Quantity Qty(int value) => new(value);

    /// <summary>The employee who moves stock in these tests.</summary>
    public static readonly UserId Clerk = UserId.New();

    public static MovementReference AnyReceipt() => MovementReference.ForReceipt(Guid.CreateVersion7());

    public static MovementReference AnyOrder() => MovementReference.ForOrder(OrderId.New());

    public static MovementReference AnyTransfer() => MovementReference.ForTransfer(TransferId.New());

    /// <summary>A balance with the given stock, built only through public behavior.</summary>
    public static InventoryBalance Balance(int onHand, int reserved = 0)
    {
        var balance = InventoryBalance.Open(WarehouseId.New(), ProductId.New());

        if (onHand > 0)
        {
            balance.Receive(Qty(onHand), AnyReceipt(), Clerk, Now);
        }

        if (reserved > 0)
        {
            var result = balance.Reserve(Qty(reserved));
            if (result.IsFailure)
            {
                throw new InvalidOperationException("Test setup is invalid: " + result.Error.Message);
            }
        }

        return balance;
    }
}
