using Fusi.Api.DataServices.PgSql;
using Microsoft.Extensions.Logging;
using System;

namespace Cadmus.Biblio.Ef;

/// <summary>
/// Seeder of the bibliographic PostgreSQL database (see
/// <see cref="PgSqlDumpSeeder"/>). Seeding creates the database with its
/// schema when it does not exist (an existing empty database just gets the
/// schema), and then calls <see cref="DatabaseCreated"/>, e.g. to add mock
/// data. The data are ready when the database has the schema: an empty
/// bibliography is a valid state, as its data are entered by users. Any
/// existing database with data is never changed, and a database containing
/// tables not belonging to the bibliography is never touched.
/// </summary>
public sealed class BiblioDbSeeder : PgSqlDumpSeeder
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BiblioDbSeeder"/> class.
    /// </summary>
    /// <param name="connectionString">The connection string to the
    /// bibliographic database (not a template: it must include the database
    /// name).</param>
    /// <param name="logger">The optional logger.</param>
    /// <exception cref="ArgumentNullException">connectionString</exception>
    /// <exception cref="ArgumentException">no database name in connection
    /// string</exception>
    public BiblioDbSeeder(string connectionString, ILogger? logger = null)
        : base(connectionString, null, logger)
    {
    }

    /// <summary>
    /// The optional action to run once the database (or its schema) has
    /// just been created, e.g. to add mock data. It is not called for an
    /// existing database.
    /// </summary>
    public Action? DatabaseCreated { get; init; }

    /// <summary>
    /// The service name.
    /// </summary>
    protected override string ServiceName => "Biblio";

    /// <summary>
    /// The main table.
    /// </summary>
    protected override string MainTable => "work";

    /// <summary>
    /// The name of the data items.
    /// </summary>
    protected override string DataName => "works";

    /// <summary>
    /// Gets the bibliographic database schema.
    /// </summary>
    /// <returns>SQL.</returns>
    protected override string GetSchema() => EfHelper.GetSchema();

    /// <summary>
    /// Calls <see cref="DatabaseCreated"/> when the database was created.
    /// </summary>
    /// <param name="created">True if the database was just created.</param>
    protected override void OnDatabaseEnsured(bool created)
    {
        if (created && DatabaseCreated != null)
        {
            Logger.LogInformation("Running the actions for the new database " +
                "{Name}...", DatabaseName);
            DatabaseCreated();
        }
    }
}
