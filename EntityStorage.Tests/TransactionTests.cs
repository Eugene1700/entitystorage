using System;
using System.Linq;
using System.Threading.Tasks;
using EntityStorage.Abstract;
using EntityStorage.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace EntityStorage.Tests
{
    public class TransactionTests
    {
        [TestCase(TranslatorMode.EFOnly)]
        [TestCase(TranslatorMode.Full)]
        public async Task ExplicitTransaction_RollsBackCreateUpdateAndDelete(TranslatorMode mode)
        {
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            await using var context = new TransactionContext(new DbContextOptionsBuilder()
                .UseSqlite(connection).Options);
            await context.Database.EnsureCreatedAsync();
            var storage = new EFEntityStorage<TransactionContext>(context, new Clock(), new TestMode(mode));
            var updatedId = await storage.Create(new TestModel { Count = 1 });
            var deletedId = await storage.Create(new TestModel { Count = 2 });

            await using (var transaction = await context.Database.BeginTransactionAsync())
            {
                await storage.Create(new TestModel { Count = 3 });
                await storage.Update<TestModel>(x => x.Id == updatedId, x => new TestModel { Count = 10 });
                await storage.Remove<TestModel>(x => x.Id == deletedId);
                Assert.That(storage.Select<TestModel>().Select(x => x.Count).ToArray(), Is.EquivalentTo(new[] { 10, 3 }));
                await transaction.RollbackAsync();
            }

            Assert.That(storage.Select<TestModel>().Select(x => x.Count).ToArray(), Is.EquivalentTo(new[] { 1, 2 }));
        }

        private sealed class TestMode(TranslatorMode mode) : IMode
        {
            public TranslatorMode TranslatorMode => mode;
        }

        private sealed class TransactionContext(DbContextOptions options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<TestModel>();
        }
    }
}
