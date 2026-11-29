using Cadmus.Biblio.Core;
using Cadmus.Biblio.Ef;
using Fusi.Api.DataServices;
using Fusi.Api.DataServices.PgSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;

namespace Cadmus.Biblio.Api.Controllers;

/// <summary>
/// Status of the bibliographic data service.
/// </summary>
public sealed class BiblioStatus : DataServiceStatus
{
    /// <summary>
    /// The data service name.
    /// </summary>
    public const string NAME = "Biblio";

    /// <summary>
    /// Initializes a new instance of the <see cref="BiblioStatus"/> class.
    /// </summary>
    public BiblioStatus() : base(NAME)
    {
    }
}

/// <summary>
/// Options for the bibliographic services.
/// </summary>
public class BiblioServicesOptions : PgSqlDumpDataOptions
{
    /// <summary>
    /// The configuration section name.
    /// </summary>
    public const string SECTION_NAME = "Biblio";

    /// <summary>
    /// The optional action to run once the database has just been created,
    /// receiving the service provider (e.g. to add mock data).
    /// </summary>
    public Action<IServiceProvider>? DatabaseCreated { get; set; }
}

/// <summary>
/// Extensions to <see cref="IServiceCollection"/> for the bibliographic
/// services.
/// </summary>
public static class BiblioServiceExtensions
{
    /// <summary>
    /// Gets the bibliographic services options from configuration: the
    /// connection string is the template in <c>ConnectionStrings:Biblio</c>
    /// filled with <c>DatabaseNames:Biblio</c> (default
    /// <c>cadmus-biblio</c>); the other options come from the <c>Biblio</c>
    /// section. When <c>Biblio:InitializationDelaySeconds</c> is not set, the
    /// legacy <c>Seed:BiblioDelay</c> setting is used.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>Options.</returns>
    /// <exception cref="ArgumentNullException">config</exception>
    public static BiblioServicesOptions GetBiblioOptions(IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return PgSqlDumpDataOptions.FromConfiguration<BiblioServicesOptions>(
            config, "cadmus-biblio", BiblioServicesOptions.SECTION_NAME,
            templateName: "Biblio", databaseNameKey: "DatabaseNames:Biblio",
            legacyDelayKey: "Seed:BiblioDelay");
    }

    /// <summary>
    /// Adds the bibliographic services: the repository
    /// (<see cref="IBiblioRepository"/>, PostgreSQL), the data service status
    /// (<see cref="BiblioStatus"/>), seeder (<see cref="BiblioDbSeeder"/>),
    /// health check, and background initialization, which creates the
    /// database when missing without blocking the startup, and the
    /// controllers, which return 503 until the database is ready. This is
    /// idempotent. In a host calling <c>AddControllersAsServices</c>, call
    /// this before it.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="options">The options.</param>
    /// <returns>Services.</returns>
    /// <exception cref="ArgumentNullException">services or options</exception>
    public static IServiceCollection AddBiblioServices(
        this IServiceCollection services, BiblioServicesOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        options.Validate();
        if (services.Any(d => d.ServiceType == typeof(BiblioStatus)))
            return services;

        string cs = options.ConnectionString!;
        services.AddTransient<IBiblioRepository>(
            _ => new EfBiblioRepository(cs, "pgsql"));

        services.AddDataService<BiblioStatus, BiblioDbSeeder>(options,
            sp => new BiblioDbSeeder(cs,
                sp.GetRequiredService<ILoggerFactory>()
                  .CreateLogger<BiblioDbSeeder>())
            {
                DatabaseCreated = options.DatabaseCreated == null
                    ? null
                    : () => options.DatabaseCreated(sp)
            });

        services.AddControllers()
            .AddApplicationPart(typeof(AuthorController).Assembly);
        return services;
    }

    /// <summary>
    /// Adds the bibliographic services, reading their options from the
    /// specified configuration (see <see cref="GetBiblioOptions"/>).
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="configure">The optional action to customize the options
    /// read from configuration.</param>
    /// <returns>Services.</returns>
    /// <exception cref="ArgumentNullException">services or config</exception>
    public static IServiceCollection AddBiblioServices(
        this IServiceCollection services, IConfiguration config,
        Action<BiblioServicesOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        BiblioServicesOptions options = GetBiblioOptions(config);
        configure?.Invoke(options);
        return services.AddBiblioServices(options);
    }
}
