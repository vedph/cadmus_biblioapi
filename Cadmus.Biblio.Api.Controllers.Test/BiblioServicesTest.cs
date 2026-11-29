using Cadmus.Biblio.Core;
using Cadmus.Biblio.Ef;
using Fusi.Api.DataServices;
using Fusi.DbManager.PgSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Cadmus.Biblio.Api.Controllers.Test;

public sealed class BiblioServicesTest : IDisposable
{
    private const string CST = "Server=localhost;port=5432;Database={0};" +
        "User Id=postgres;Password=postgres";

    private readonly PgSqlDbManager _manager = new(CST);
    private readonly string _dbName =
        "biblio-seeder-test-" + Guid.NewGuid().ToString("N")[..8];

    private string ConnectionString => string.Format(
        CultureInfo.InvariantCulture, CST, _dbName);

    private long Count(string table)
    {
        using NpgsqlConnection connection = new(ConnectionString);
        connection.Open();
        using NpgsqlCommand cmd = new($"SELECT COUNT(*) FROM {table}",
            connection);
        return Convert.ToInt64(cmd.ExecuteScalar(),
            CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        NpgsqlConnection.ClearAllPools();
        if (_manager.Exists(_dbName)) _manager.RemoveDatabase(_dbName);
    }

    [Fact]
    public async Task Seed_NewDatabase_CreatesSchemaAndCallsActionOnce()
    {
        int calls = 0;
        BiblioDbSeeder seeder = new(ConnectionString)
        {
            DatabaseCreated = () => calls++
        };
        Assert.False((await seeder.CheckAsync(
            TestContext.Current.CancellationToken)).IsReady);

        DataReadiness readiness = await seeder.SeedAsync(
            TestContext.Current.CancellationToken);

        Assert.True(readiness.IsReady);
        Assert.Equal(0, Count("author"));
        Assert.Equal(1, calls);

        // an existing database is not created again
        await seeder.SeedAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Seed_ExistingDatabaseWithData_Untouched()
    {
        await new BiblioDbSeeder(ConnectionString).SeedAsync(
            TestContext.Current.CancellationToken);
        new EfBiblioRepository(ConnectionString, "pgsql").AddAuthor(
            new Author { First = "John", Last = "Doe" });
        int calls = 0;

        DataReadiness readiness = await new BiblioDbSeeder(ConnectionString)
        {
            DatabaseCreated = () => calls++
        }.SeedAsync(TestContext.Current.CancellationToken);

        Assert.True(readiness.IsReady);
        Assert.Equal(1, Count("author"));
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Seed_ForeignDatabase_NeverChanged()
    {
        _manager.CreateDatabase(_dbName,
            "CREATE TABLE other(id INT); INSERT INTO other VALUES (1);", null);
        BiblioDbSeeder seeder = new(ConnectionString);

        Assert.Contains("not belonging to Biblio",
            seeder.GetSeedingUnavailableReason());
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => seeder.SeedAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, Count("other"));
    }

    private static IConfiguration GetConfig(Dictionary<string, string?> s)
    {
        Dictionary<string, string?> all = new()
        {
            ["ConnectionStrings:Biblio"] = "Server=h;Database={0};"
        };
        foreach (var p in s) all[p.Key] = p.Value;
        return new ConfigurationBuilder().AddInMemoryCollection(all).Build();
    }

    [Fact]
    public void GetBiblioOptions_LegacySettings()
    {
        BiblioServicesOptions options = BiblioServiceExtensions
            .GetBiblioOptions(GetConfig(new()
            {
                ["DatabaseNames:Biblio"] = "my-biblio",
                ["Seed:BiblioDelay"] = "25"
            }));

        Assert.Equal("Server=h;Database=my-biblio;", options.ConnectionString);
        Assert.Equal(25, options.InitializationDelaySeconds);
        Assert.True(options.StopOnInitializationFailure);
    }

    [Fact]
    public void GetBiblioOptions_DefaultDatabaseAndSection()
    {
        BiblioServicesOptions options = BiblioServiceExtensions
            .GetBiblioOptions(GetConfig(new()
            {
                ["Biblio:StopOnInitializationFailure"] = "false"
            }));

        Assert.Equal("Server=h;Database=cadmus-biblio;",
            options.ConnectionString);
        Assert.False(options.StopOnInitializationFailure);
    }

    [Fact]
    public void AddBiblioServices_RegistersAll_Idempotently()
    {
        ServiceCollection services = new();
        services.AddLogging();
        IConfiguration config = GetConfig([]);

        services.AddBiblioServices(config);
        services.AddBiblioServices(config);

        Assert.Single(services, d => d.ServiceType == typeof(BiblioStatus));
        Assert.Single(services, d => d.ServiceType == typeof(IBiblioRepository));
        Assert.Single(services, d => d.ServiceType == typeof(IHostedService) &&
            d.ImplementationFactory != null);
        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.Equal(BiblioStatus.NAME,
            provider.GetServices<DataServiceStatus>().Single().Name);
    }

    [Fact]
    public void AddBiblioServices_NoConnectionString_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddBiblioServices(
                new ConfigurationBuilder().Build()));
    }
}
