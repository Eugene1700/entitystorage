using System;

namespace EntityStorage.Abstract
{
    public interface IEntityStorageClock
    {
        public DateTimeOffset Now { get; }
    }
}