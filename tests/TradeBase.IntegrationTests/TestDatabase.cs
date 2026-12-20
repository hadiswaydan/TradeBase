using Microsoft.Data.SqlClient;
using TradeBase.BuildingBlocks.Infrastructure;

namespace TradeBase.IntegrationTests;

/// <summary>
/// Where the integration tests make their throwaway databases. Every fixture asks here.
/// </summary>
public static class TestDatabase
{
    /// <summary>
    /// A connection string to a new, unique database on the server in the shared connection
    /// string (<see cref="SharedSettings"/>). The fixture creates it by applying the
    /// migrations, and deletes it when its tests are done. The database name in the shared
    /// connection string is replaced, so the tests never touch that database.
    /// </summary>
    public static string NewConnectionString()
    {
        var builder = new SqlConnectionStringBuilder(SharedSettings.ConnectionString())
        {
            InitialCatalog = $"TradeBase_Tests_{Guid.NewGuid():N}",
        };
        return builder.ConnectionString;
    }
}
