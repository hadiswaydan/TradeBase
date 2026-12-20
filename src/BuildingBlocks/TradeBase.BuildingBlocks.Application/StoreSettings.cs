using TradeBase.SharedKernel.Domain;

namespace TradeBase.BuildingBlocks.Application;

/// <summary>
/// Settings that apply to the whole store, read once from configuration at startup.
/// </summary>
/// <param name="Currency">
/// The one currency TradeBase sells in (spec 1.1). Use cases attach it to every amount a client
/// sends, so clients never choose a currency.
/// </param>
public sealed record StoreSettings(Currency Currency);
