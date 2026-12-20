using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;

namespace TradeBase.BuildingBlocks.Infrastructure;

/// <summary>
/// Reads <c>appsettings.Shared.json</c>, at the root of the repository: the one place the
/// database connection string is written. The hosts, the <c>dotnet ef</c> tools and the
/// integration tests all get it from here.
/// </summary>
/// <remarks>
/// To use another database, don't edit the file: set the environment variable
/// <c>ConnectionStrings__TradeBase</c>. It overrides the file everywhere.
/// </remarks>
public static class SharedSettings
{
    public const string FileName = "appsettings.Shared.json";

    /// <summary>The name under <c>ConnectionStrings</c>, as in <c>GetConnectionString("TradeBase")</c>.</summary>
    public const string ConnectionStringName = "TradeBase";

    /// <summary>
    /// For the API and the Worker: adds the shared file as their lowest-priority settings, so
    /// their own appsettings, user secrets and environment variables override it. A deployed app
    /// has no repository around it, finds no file, and takes everything from its environment.
    /// </summary>
    public static void AddSharedSettings(this IConfigurationManager configuration, string contentRootPath)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var file = FindFile(contentRootPath);
        if (file is null)
        {
            return;
        }

        var source = new JsonConfigurationSource { Path = file };
        source.ResolveFileProvider();
        configuration.Sources.Insert(0, source);
    }

    /// <summary>
    /// For the <c>dotnet ef</c> tools and the integration tests, which have no host to read
    /// settings for them: the shared file, overridden by environment variables.
    /// </summary>
    public static string ConnectionString()
    {
        var builder = new ConfigurationBuilder();

        // dotnet ef runs in the project folder; tests run in their bin folder. Either way, the
        // file is found by looking upwards.
        var file = FindFile(Directory.GetCurrentDirectory()) ?? FindFile(AppContext.BaseDirectory);
        if (file is not null)
        {
            builder.AddJsonFile(file);
        }

        builder.AddEnvironmentVariables();

        var connectionString = builder.Build().GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured. Put it in {FileName} at the " +
                $"root of the repository, or in the environment variable ConnectionStrings__{ConnectionStringName}.");
        }

        return connectionString;
    }

    /// <summary>Looks for the shared file in <paramref name="startDirectory"/> and each folder above it.</summary>
    private static string? FindFile(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, FileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
