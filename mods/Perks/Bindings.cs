using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Perks
{
    internal static partial class Bindings
    {
        internal static void Validate()
        {
            Runtime.Unavailable.Clear();
            foreach (Definition entry in Catalogue.All)
            {
                Exception error = Check(entry.Slug);
                string difference = error?.Message;
                if (difference == null)
                    continue;
                Runtime.Unavailable[entry.Slug] = error is ShapeDifference ? difference : error.GetType().Name;
                Runtime.Report("shape:" + entry.Slug,
                    entry.Slug + " is not working with this game version: " + difference);
            }
        }

        private static MethodInfo PatchTarget(Target target) =>
            target.Type == typeof(GameItem) && target.Name == "GetNegociatedValue" ? FindPrice() : target.Method;

        internal static void Enable()
        {
            Validate();
            var harmony = new Harmony(PerkMod.HarmonyId);
            var installed = new HashSet<MethodInfo>();
            foreach (Target target in Targets)
            {
                if (!target.Perks.Any(perk => !Runtime.Unavailable.ContainsKey(perk)))
                    continue;
                try
                {
                    MethodInfo method = PatchTarget(target);
                    HarmonyMethod Patch(string name) => name == null ? null
                        : new HarmonyMethod(LookupMethod(target.Patch, name, null));
                    harmony.Patch(method, Patch(target.Prefix), Patch(target.Postfix), null, Patch(target.Finalizer));
                    installed.Add(method);
                }
                catch (Exception error)
                {
                    foreach (string slug in target.Perks)
                        Runtime.Unavailable[slug] = target.Type.Name + "." + target.Name + ": " + error.GetType().Name;
                    Runtime.Fault("patching " + target.Type.Name + "." + target.Name, error);
                }
            }
            RemoveIncomplete(harmony, installed);
        }

        private static void RemoveIncomplete(Harmony harmony, HashSet<MethodInfo> installed)
        {
            // A failed installation must not leave half a perk's targets patched.
            foreach (Target target in Targets)
                if (target.Perks.All(perk => Runtime.Unavailable.ContainsKey(perk)))
                {
                    MethodInfo method = PatchTarget(target);
                    if (method != null && installed.Contains(method))
                    {
                        try
                        { harmony.Unpatch(method, HarmonyPatchType.All, PerkMod.HarmonyId); }
                        catch (Exception error)
                        {
                            Runtime.Fault("removing an incomplete patch on " + target.Type.Name + "." + target.Name,
                                error);
                        }
                    }
                }
        }
    }
}
