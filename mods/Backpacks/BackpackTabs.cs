using System;
using System.Reflection;
using HarmonyLib;

using LocalMods;

namespace Backpacks
{
    internal static partial class Backpacks
    {
        private static readonly Lazy<MethodInfo> tabMethod = new Lazy<MethodInfo>(() =>
            AccessTools.Method(typeof(StorageExpansionHelper), "AddTabs", new[] { typeof(GameItem), typeof(int) }));
        internal static Func<MethodInfo> FindAddTabs = () => tabMethod.Value;
        internal static Func<bool> TabsAvailable = CheckTabs;
        internal static Action<GameItem, int> AddTabs = (item, count) =>
        {
            MethodInfo method = CheckedTabs();
            if (method == null)
                throw new InvalidOperationException("Storage tab method differs");
            method.Invoke(null, new object[] { item, count });
        };

        // Backpack pages are called Compartments. A page
        // without a name gets one; a name the player has given is left alone.
        internal static string PageName(int index) => index == 0 ? TextTable.Get(TextKeys.TabMain)
            : TextTable.Get(TextKeys.TabCompartment, index + 1);
        internal static Action<GameItem, int> NamePages = (item, pages) =>
        {
            for (int i = 0; i < pages; i++)
                if (StorageExpansionHelper.GetTabName(item, i) == null)
                    StorageExpansionHelper.SetTabName(item, i, PageName(i));
        };

        internal static void ExpandTabs(GameItem item, int count) => ShownContent.Run(item, () =>
        {
            try
            {
                AddTabs(item, count);
            }
            finally
            {
                // The game can replace the window child before validation throws.
                BackpackWindowLayout.Track(item.contentWindow?.child as MachineryPanelRow);
            }
        });

        internal static bool Fits(MethodInfo method)
        {
            if (method == null || !method.IsStatic || method.ContainsGenericParameters
                || method.ReturnType != typeof(void))
                return false;
            ParameterInfo[] args = method.GetParameters();
            return args.Length == 2 && args[0].ParameterType == typeof(GameItem)
                && args[1].ParameterType == typeof(int);
        }

        private static bool CheckTabs()
        {
            if (CheckedTabs() != null)
                return true;
            Storage.Fault("backpack tabs shape", new InvalidOperationException("Storage tab method differs"));
            return false;
        }

        private static void EnsureTabs(GameItem item, int extra)
        {
            int[] current = Current(item);
            if (current == null)
                throw new InvalidOperationException("Missing backpack window");
            int missing = extra + 1 - current[2];
            if (missing <= 0)
                return;
            if (!TabsAvailable())
                throw new InvalidOperationException("Storage tab method differs");
            ExpandTabs(item, missing);
            if (Current(item)[2] < extra + 1)
                throw new InvalidOperationException("Backpack tabs did not grow");
            EmptyBagCarry.Prepare(item);
        }

        private static Func<MethodInfo> checkedTabLookup;
        private static MethodInfo checkedTabs;

        private static MethodInfo CheckedTabs()
        {
            if (checkedTabLookup != FindAddTabs)
            {
                MethodInfo candidate = FindAddTabs();
                checkedTabs = Fits(candidate) ? candidate : null;
                checkedTabLookup = FindAddTabs;
            }
            return checkedTabs;
        }
    }
}
