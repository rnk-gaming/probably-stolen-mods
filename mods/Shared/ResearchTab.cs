using System;
using System.Reflection;

namespace LocalMods
{
    // Compiled into each mod: every caller uses the same id and shared table key.
    internal static class ResearchTab
    {
        internal const string Id = "rnk.off-the-books";
        internal const string LabelKey = "research_tab_label";
        internal static Func<MethodInfo> Lookup = () => typeof(ModHelper).GetMethod("SetNetworkTabLabel",
            BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(Func<string>) }, null);

        private static bool reported;
        private static Func<MethodInfo> checkedLookup;
        private static MethodInfo setter;

        internal static string Register(Action<string, Exception> report)
        {
            try
            {
                MethodInfo method = Setter();
                string initial = Word();
                Func<string> label = () =>
                {
                    try
                    {
                        return Word();
                    }
                    catch (Exception error)
                    {
                        Fault(report, error);
                        return initial;
                    }
                };
                // Reflection keeps a missing optional API outside the caller's JIT boundary.
                method.Invoke(null, new object[] { Id, label });
                return Id;
            }
            catch (Exception error)
            {
                Fault(report, error);
                return "";
            }
        }

        private static MethodInfo Setter()
        {
            // The lookup seam changes only in tests; production checks once per assembly load.
            if (!ReferenceEquals(checkedLookup, Lookup))
            {
                checkedLookup = Lookup;
                setter = null;
                MethodInfo method = Lookup();
                if (MemberShape.Method(method, typeof(void), true, true, typeof(string), typeof(Func<string>)))
                    setter = method;
            }
            return setter ?? throw new MissingMethodException("SetNetworkTabLabel shape differs.");
        }

        private static string Word()
        {
            string text = TextTable.Get(LabelKey);
            if (string.IsNullOrEmpty(text) || text == LabelKey)
                throw new InvalidOperationException("Missing research tab text: " + LabelKey);
            return text;
        }

        private static void Fault(Action<string, Exception> report, Exception error) =>
            FaultGuard.Report(ref reported,
                "registering the Off the Books research tab; using the first tab if unavailable", report, error);
    }
}
