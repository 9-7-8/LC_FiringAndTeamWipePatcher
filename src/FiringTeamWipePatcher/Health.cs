using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace FiringTeamWipePatcher
{
    /// <summary>Finds patches that use game code that's gone, without running them. When a patch like that runs, it stops the code
    /// it's on. If that's the code that ends a round, the round never finishes. ConfigurableWipe 0.1.0 did this in a game test
    /// on 2026-11-30. This only checks the patch's own code, not the methods it calls.</summary>
    internal static class Health
    {
        static readonly Dictionary<MethodInfo, string> results = new Dictionary<MethodInfo, string>();

        /// <summary>What's missing, or null if nothing was found. Each patch is only checked once.</summary>
        internal static string Missing(MethodInfo patch)
        {
            if (patch == null) return null;
            if (results.TryGetValue(patch, out string result)) return result;
            try
            {
                // this looks up everything the patch uses
                foreach (var _ in PatchProcessor.ReadMethodBody(patch)) { }
                result = null;
            }
            catch (Exception e)
            {
                var cause = e;
                while (cause.InnerException != null) cause = cause.InnerException;
                string name = $"{patch.DeclaringType?.FullName}.{patch.Name}";
                if (cause is MissingMemberException || cause is TypeLoadException)
                {
                    result = cause.Message;
                    Plugin.Log.LogWarning($"{name} uses something that's gone: {cause.Message}");
                }
                else
                {
                    // that doesn't mean anything is missing, so don't treat it as broken
                    result = null;
                    Plugin.Log.LogInfo($"{name} couldn't be checked: {e.GetType().Name}: {e.Message}");
                }
            }
            return results[patch] = result;
        }
    }
}
