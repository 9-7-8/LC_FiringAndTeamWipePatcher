using System;
using System.Linq;

namespace FiringTeamWipePatcher
{
    /// <summary>The automated game test. Only the flag is here so far: the test itself still needs to be rewritten for the new
    /// design. During a test, mods that haven't passed one yet can also be put in charge.</summary>
    internal static class SelfTest
    {
        internal static readonly bool Wanted = Environment.GetCommandLineArgs().Contains("--ftwp-selftest");
    }
}
