using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace SpireVersus.Integration
{
    internal sealed class StartupHooks
    {
        private readonly Harmony harmony;
        private readonly List<(MethodInfo Target, MethodInfo Callback, bool Prefix)> hooks = new();

        public StartupHooks(Harmony harmony) => this.harmony = harmony;

        public static MethodInfo RequireDeclared(Type type, string name, params Type[] parameters) =>
            RequireDeclared(type, name, method => method.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters));

        public static MethodInfo RequireDeclared(Type type, string name, Func<MethodInfo, bool> matches)
        {
            var methods = AccessTools.GetDeclaredMethods(type)
                .Where(method => method.Name == name && matches(method)).ToArray();
            if (methods.Length != 1)
                throw new InvalidOperationException($"Expected one declared method matching {type.FullName}.{name}; found {methods.Length}.");
            return methods[0];
        }

        public void Add(MethodInfo target, Type patchType, string callback, bool prefix)
        {
            var patch = RequireDeclared(patchType, callback, method => method.IsStatic);
            if (hooks.Any(hook => hook.Target == target && hook.Callback == patch))
                throw new InvalidOperationException($"Duplicate startup hook {patch.Name} on {target.DeclaringType.FullName}.{target}.");
            hooks.Add((target, patch, prefix));
        }

        public void Apply()
        {
            var stale = harmony.GetPatchedMethods().ToArray();
            if (stale.Length > 0)
            {
                var failures = Remove(stale);
                if (failures.Count > 0)
                    throw new AggregateException("Could not clear Spire Versus hooks from a previous initialization.", failures);
            }

            var attempted = new HashSet<MethodInfo>();
            foreach (var (target, callback, prefix) in hooks)
            {
                attempted.Add(target);
                try
                {
                    var patch = new HarmonyMethod(callback);
                    harmony.Patch(target, prefix: prefix ? patch : null, postfix: prefix ? null : patch);
                }
                catch (Exception error)
                {
                    var failure = new InvalidOperationException(
                        $"Could not install {callback.DeclaringType.Name}.{callback.Name} on {target.DeclaringType.FullName}.{target}.", error);
                    var rollback = Remove(attempted);
                    if (rollback.Count == 0) throw failure;
                    rollback.Insert(0, failure);
                    throw new AggregateException("Spire Versus hook installation and rollback failed.", rollback);
                }
            }
        }

        private List<Exception> Remove(IEnumerable<MethodBase> targets)
        {
            var failures = new List<Exception>();
            foreach (var target in targets)
            {
                if (Harmony.GetPatchInfo(target)?.Owners.Contains(harmony.Id) != true) continue;
                try { harmony.Unpatch(target, HarmonyPatchType.All, harmony.Id); }
                catch (Exception error)
                {
                    failures.Add(new InvalidOperationException($"Could not remove Spire Versus hooks from {target.DeclaringType.FullName}.{target}.", error));
                }
            }
            return failures;
        }
    }
}
