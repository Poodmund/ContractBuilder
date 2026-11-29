using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Expansions.Missions;
using HarmonyLib;

namespace ContractBuilder
{
    /// <summary>
    /// Redirects where the Mission Builder saves and loads user projects while in contract mode.
    ///
    /// Every user-project path in the game is built from MissionsUtils.UsersMissionsPath. That getter
    /// is tiny, so Mono may inline it into its callers, which means patching the getter itself wouldn't
    /// reliably take effect. Instead, this scans the Mission Builder's code for every method that calls
    /// the getter and rewrites those calls (a transpiler) to ContractBuilderEnvironment.UsersMissionsPath,
    /// which returns the Contract Builder folder in contract mode and the stock folder otherwise.
    /// </summary>
    public static class ProjectPathPatcher
    {
        /// <summary>Stock path getters and the methods that replace them (UsersMissionsPath, StockMissionsPath).</summary>
        private static readonly Dictionary<MethodInfo, MethodInfo> replacements = new Dictionary<MethodInfo, MethodInfo>();

        public static void Apply(Harmony harmony)
        {
            foreach (var name in new[] { "UsersMissionsPath", "StockMissionsPath" })
            {
                var getter = AccessTools.PropertyGetter(typeof(MissionsUtils), name);
                var replacement = AccessTools.Method(typeof(ContractBuilderEnvironment), name);
                if (getter == null || replacement == null)
                {
                    ContractBuilderMode.LogWarning("Couldn't find MissionsUtils." + name + "; that path won't be redirected.");
                    continue;
                }
                replacements[getter] = replacement;
            }
            if (replacements.Count == 0) return;

            var transpiler = new HarmonyMethod(AccessTools.Method(typeof(ProjectPathPatcher), "Transpiler"));
            var patched = new List<string>();
            Type[] types;
            try
            {
                types = typeof(MissionsUtils).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                types = e.Types;
            }

            foreach (var type in types)
            {
                if (type == null || type.Namespace == null || !type.Namespace.StartsWith("Expansions.Missions")) continue;
                if (type.ContainsGenericParameters) continue;

                MethodInfo[] methods;
                try
                {
                    methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                              BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (var method in methods)
                {
                    if (replacements.ContainsKey(method) || method.IsAbstract || method.ContainsGenericParameters) continue;
                    if (!CallsStockGetter(method)) continue;
                    try
                    {
                        harmony.Patch(method, transpiler: transpiler);
                        patched.Add(type.Name + "." + method.Name);
                    }
                    catch (Exception e)
                    {
                        ContractBuilderMode.LogWarning("Couldn't redirect project paths in " + type.Name + "." + method.Name + ": " + e.Message);
                    }
                }
            }

            ContractBuilderMode.Log("Project and stock folders redirected in " + patched.Count + " methods: " + string.Join(", ", patched.ToArray()));
        }

        private static bool CallsStockGetter(MethodBase method)
        {
            try
            {
                foreach (var instruction in PatchProcessor.ReadMethodBody(method))
                {
                    var called = instruction.Value as MethodInfo;
                    if (called != null && replacements.ContainsKey(called)) return true;
                }
            }
            catch (Exception)
            {
                // Methods without a readable body (extern, etc.) are skipped
            }
            return false;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var instruction in instructions)
            {
                MethodInfo target;
                var called = instruction.operand as MethodInfo;
                if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                    called != null && replacements.TryGetValue(called, out target))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = target;
                }
                yield return instruction;
            }
        }
    }
}
