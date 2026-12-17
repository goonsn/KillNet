using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;

namespace KillNetSelector
{
    // BepInEx 5 preloader entry point. By the time a plugin reaches Awake the loader
    // has already rejected incompatible pairs, and another mod may already be running.
    public static class Patcher
    {
        public static IEnumerable<string> TargetDLLs => new[] { "UnityEngine.CoreModule.dll" };

        public static void Patch(AssemblyDefinition assembly)
        {
            // BepInEx inserts Initialize and Start first. JIT-compiling Start in preloader
            // Finish binds Unity's internal calls too early on Proton (DontDestroyOnLoad).
            var module = assembly.MainModule;
            var entry = module.GetType("UnityEngine.Application")?.Methods.FirstOrDefault(m => m.Name == ".cctor");
            var start = entry?.Body.Instructions.FirstOrDefault(i =>
                i.OpCode == Mono.Cecil.Cil.OpCodes.Call && i.Operand is MethodReference call &&
                call.DeclaringType.FullName == "BepInEx.Bootstrap.Chainloader" && call.Name == "Start");
            if (start == null)
            {
                Logger.CreateLogSource("KillNet selector").LogWarning("Nonstandard BepInEx entry point. Using plugin incompatibilities.");
                return;
            }
            var il = entry.Body.GetILProcessor();
            var install = module.ImportReference(typeof(Patcher).GetMethod(nameof(Install)));
            il.InsertBefore(start, il.Create(Mono.Cecil.Cil.OpCodes.Call, install));
        }

        public static void Install()
        {
            try
            {
                InstallHook();
            }
            catch (Exception error)
            {
                Logger.CreateLogSource("KillNet selector").LogError("Using plugin incompatibilities. " + error);
            }
        }

        private static void InstallHook()
        {
            var harmony = new Harmony("dev.killcraft.selector");
            harmony.Patch(AccessTools.Method(typeof(Chainloader), nameof(Chainloader.Start)),
                transpiler: new HarmonyMethod(typeof(Patcher), nameof(AfterDiscovery)));
        }

        // Run once in Chainloader.Start, after cache reads/writes but before dependency
        // resolution. Leave every other TypeLoader caller (including other patchers) alone.
        private static IEnumerable<CodeInstruction> AfterDiscovery(IEnumerable<CodeInstruction> code)
        {
            bool found = false;
            foreach (CodeInstruction instruction in code)
            {
                yield return instruction;
                if (instruction.opcode != OpCodes.Call || !(instruction.operand is MethodInfo method)
                    || method.DeclaringType != typeof(TypeLoader) || method.Name != nameof(TypeLoader.FindPluginTypes)
                    || method.ReturnType != typeof(Dictionary<string, List<PluginInfo>>))
                {
                    continue;
                }
                if (found) throw new InvalidOperationException("Ambiguous BepInEx plugin discovery.");
                found = true;
                yield return new CodeInstruction(OpCodes.Dup);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Patcher), nameof(SelectPlugins)));
            }
            if (!found) throw new InvalidOperationException("Could not find BepInEx 5 plugin discovery.");
        }

        private static void SelectPlugins(Dictionary<string, List<PluginInfo>> plugins)
        {
            Selection.Choose(plugins.Values, plugin => plugin.Metadata.GUID, options =>
            {
                var log = Logger.CreateLogSource("KillNet selector");
                try
                {
                    string selected = StartupDialog.Show(options);
                    log.LogInfo("Multiplayer selection for this launch: " + (selected ?? "none"));
                    return selected;
                }
                catch (Exception error)
                {
                    log.LogError("Could not display the multiplayer choice. Skipping conflicting mods. " + error.Message);
                    return null;
                }
            });
        }
    }
}
