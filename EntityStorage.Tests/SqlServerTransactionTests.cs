using System;
using System.Linq;
using System.Threading.Tasks;
using System.Transactions;
using EntityStorage.Core;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace EntityStorage.Tests;

[Category("SqlServerIntegration")]
[NonParallelizable]
public class SqlServerTransactionTests
{
    private string databaseName;
    private string connectionString;
    private string masterConnectionString;
    private bool databaseCreated;

    [SetUp]
    public async Task SetUp()
    {
        databaseCreated = false;
        var configured = Environment.GetEnvironmentVariable("ENTITYSTORAGE_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
            Assert.Ignore("Set ENTITYSTORAGE_TEST_SQLSERVER to a dedicated SQL Server test instance (CREATE DATABASE permission required).");
        if (Transaction.Current != null)
            throw new InvalidOperationException("Integration fixtures cannot run inside an ambient transaction.");
        databaseName = "EntityStorage_Test_" + Guid.NewGuid().ToString("N");
        var builder = new SqlConnectionStringBuilder(configured)
        {
            InitialCatalog = "master", Enlist = false, Pooling = false,
            ConnectTimeout = 10, ApplicationName = "EntityStorage integration tests"
        };
        masterConnectionString = builder.ConnectionString;
        await ExecuteAdmin($"CREATE DATABASE [{databaseName}]");
        databaseCreated = true;
        builder.InitialCatalog = databaseName;
        builder.Enlist = true;
        connectionString = builder.ConnectionString;
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (!databaseCreated) return;
        // Delete only the unique database created by this fixture, never the configured catalog.
        if (!databaseName.StartsWith("EntityStorage_Test_", StringComparison.Ordinal)
            || !Guid.TryParseExact(databaseName.Substring("EntityStorage_Test_".Length), "N", out _))
            throw new InvalidOperationException("Unexpected test database name.");
        await ExecuteAdmin($"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}];");
        databaseCreated = false;
    }

    [TestCase(false, Description = "Without Complete, SQL Server rolls back create/update/delete after async calls.")]
    [TestCase(true, Description = "With Complete, SQL Server persists all storage operations after async calls.")]
    public async Task AmbientScope_CommitsOrRollsBackStorageWrites(bool complete)
    {
        long first;
        long second;
        await using (var seed = CreateContext())
        {
            var storage = Storage(seed);
            first = await storage.Create(new TestModel { Count = 1 });
            second = await storage.Create(new TestModel { Count = 2 });
        }
        using (var scope = Scope(IsolationLevel.Serializable))
        {
            var ambient = Transaction.Current;
            await Task.Yield();
            Assert.That(Transaction.Current, Is.SameAs(ambient));
            await using var context = CreateContext();
            await context.Database.OpenConnectionAsync();
            var storage = Storage(context);
            await storage.Create(new TestModel { Count = 3 });
            var entity = storage.Select<TestModel>().Single(x => x.Id == first);
            await storage.UpdateSingle(entity, x => new TestModel { Count = 10 });
            await storage.Remove<TestModel>(x => x.Id == second);
            if (complete) scope.Complete();
        }
        await using var verification = CreateContext();
        var values = await verification.Set<TestModel>().Select(x => x.Count).ToArrayAsync();
        Assert.That(values, Is.EquivalentTo(complete ? new[] { 10, 3 } : new[] { 1, 2 }));
    }

    [TestCase(IsolationLevel.Serializable, true, Description = "A Serializable reader holds a shared lock: an independent SaveChanges times out with SQL error -2, then succeeds after scope disposal.")]
    [TestCase(IsolationLevel.ReadCommitted, false, Description = "With locking ReadCommitted the reader releases its statement locks, allowing the independent writer to finish.")]
    public async Task ReaderScope_CanBlockIndependentSaveChanges(IsolationLevel isolation, bool expectTimeout)
    {
        long id;
        await using (var seed = CreateContext())
            id = await Storage(seed).Create(new TestModel { Count = 1 });

        using (var holderScope = Scope(isolation))
        {
            await using var holder = CreateContext();
            await holder.Database.OpenConnectionAsync();
            // Materialization completes before the writer starts: no sleeps or timing race.
            Assert.That(Storage(holder).Select<TestModel>().Single(x => x.Id == id).Count, Is.EqualTo(1));

            using (var suppressed = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled))
            {
                await using var writer = CreateContext(commandTimeout: 2);
                var write = Storage(writer).UpdateSingle(new TestModel { Id = id }, x => new TestModel { Count = 10 });
                if (expectTimeout)
                {
                    var error = await Assert.ThrowsAsync<DbUpdateException>(async () => await write);
                    Assert.That(error.InnerException, Is.TypeOf<SqlException>());
                    Assert.That(((SqlException)error.InnerException).Number, Is.EqualTo(-2));
                }
                else await write;
                suppressed.Complete();
            }
            holderScope.Complete();
        }
        // Use a fresh context after the failed SaveChanges, avoiding pending tracked entries.
        await using var recovered = CreateContext();
        Assert.That((await recovered.Set<TestModel>().AsNoTracking().SingleAsync(x => x.Id == id)).Count,
            Is.EqualTo(expectTimeout ? 1 : 10));
        await Storage(recovered).UpdateSingle(new TestModel { Id = id }, x => new TestModel { Count = 20 });
        Assert.That((await recovered.Set<TestModel>().SingleAsync(x => x.Id == id)).Count, Is.EqualTo(20));
    }

    private static TransactionScope Scope(IsolationLevel isolation) => new(TransactionScopeOption.RequiresNew,
        new TransactionOptions { IsolationLevel = isolation, Timeout = TimeSpan.FromSeconds(30) },
        TransactionScopeAsyncFlowOption.Enabled);

    private ServerContext CreateContext(int commandTimeout = 15) => new(new DbContextOptionsBuilder()
        .UseSqlServer(connectionString, sql => sql.CommandTimeout(commandTimeout)).Options);

    private static EFEntityStorage<ServerContext> Storage(ServerContext context) => new(context, new Clock(), new EfMode());
    private sealed class EfMode : IMode { public TranslatorMode TranslatorMode => TranslatorMode.EFOnly; }
    private sealed class ServerContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<TestModel>();
    }

    private async Task ExecuteAdmin(string sql)
    {
        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 60;
        await command.ExecuteNonQueryAsync();
    }
}
