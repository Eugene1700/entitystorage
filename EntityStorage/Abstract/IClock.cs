using System;

namespace EntityStorage
{
    public interface IClock
    {
        public DateTimeOffset Now { get; }
    }
}
