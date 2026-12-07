using System;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace EntityStorage.Core
{
    public class EfDbContext : DbContext
    {
        public EfDbContext(DbContextOptions dbContextOptions) : base(dbContextOptions)
        {
            
        }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var iType = typeof(IEntity);
            var types = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(s => s.GetTypes())
                .Where(p => p.IsClass && !p.IsAbstract &&
                            iType.IsAssignableFrom(p)).ToArray();
            
            //todo
            types.Select(x => x.Name).ToList().ForEach(Console.WriteLine);

            foreach (var type in types)
            {
                if (type.GetCustomAttribute<NotMappedAttribute>() != null)
                    continue;
                modelBuilder.Entity(type);
            }
            base.OnModelCreating(modelBuilder);
        }
    }
}