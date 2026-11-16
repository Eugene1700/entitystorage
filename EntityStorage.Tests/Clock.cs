using System;
using EntityStorage.Abstract;

namespace EntityStorage.Tests
{
    public class Clock : IEntityStorageClock
    {
        public DateTimeOffset Now => DateTime.UtcNow;
    }
}