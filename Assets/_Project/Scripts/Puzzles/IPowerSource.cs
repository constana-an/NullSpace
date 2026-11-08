using System;
using System.Collections.Generic;

namespace NullSpace.Puzzles
{
    public interface IPowerSource
    {
        string Id { get; }
        IReadOnlyList<string> Powers { get; }
        bool IsActive { get; }
        event Action<IPowerSource, bool> ActiveChanged;
    }
}
