using System;

namespace EntityStorage.Tests
{
    public class Clock : IClock
    {
        public DateTimeOffset Now => DateTime.UtcNow;
    }
}
