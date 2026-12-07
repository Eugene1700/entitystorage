using System.Linq;
using System.Threading.Tasks;
using EntityStorage.Core;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace EntityStorage.Tests
{
    public class FullTranslatorTests : BaseTest
    {
        public FullTranslatorTests() : base(TranslatorMode.Full) { }

        [Test]
        public async Task CreateAndReadThroughLinqToDb()
        {
            var storage = ServiceProvider.GetRequiredService<IEntityStorage>();
            var id = await storage.Create(new TestModel { Count = 7 });
            var entity = storage.Select<TestModel>().Single(x => x.Id == id);
            Assert.That(entity.Count, Is.EqualTo(7));
        }
    }
}
