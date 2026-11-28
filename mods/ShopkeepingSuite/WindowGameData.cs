using System;
using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal static partial class SuiteWindow
    {
        private static string ReadServiceName(string id)
        {
            try
            {
                // No reader is bound when enabling stopped early; the id is then the honest answer.
                if (Settings.Disabled.Contains("service_names") || findService == null)
                    return id;
                // Bound after validation: a changed game member must not enter this method's JIT boundary.
                StoreService service = findService(id);
                string text = service == null ? null : ReadServiceDisplayName(service);
                return string.IsNullOrWhiteSpace(text) ? id : text;
            }
            catch (Exception error)
            {
                SuiteMod.Fault("service name", error);
                return id;
            }
        }

        private static CustomerView ReadCustomer()
        {
            var view = new CustomerView();
            StoreClient client = !Settings.On("customer_data") || Marks.Outside() ? null : Marks.Current();
            if (client == null)
                return view;
            view.Present = true;
            view.Name = string.IsNullOrWhiteSpace(client.displayName) ? Rules.Readable(client.identifier, "")
                : client.displayName;
            view.Faction = Rules.Readable(client.clientFaction, "FACTION_");
            view.Intent = Rules.Intent(client.clientIntent.ToString());
            view.HasBudget = client.useClientBudget;
            view.Budget = Wanted.Budget(client);
            if (Marks.IsBuyer(client) && Settings.On("wanted_data") && Settings.On("sale_data"))
            {
                foreach (GameItem item in Marks.SaleItems())
                {
                    if (!Marks.Owned(item))
                        continue;
                    int demand = Wanted.Get(client, item);
                    if (demand > 0)
                        view.Wanted++;
                    if (demand == 2)
                        view.Affordable++;
                }
            }

            return view;
        }

        private static List<StandingView> ReadStanding()
        {
            return ReputationFeed.Latest;
        }

        private static Func<string, StoreService> findService;
        // Keep the optional field outside the caller's JIT boundary when its shape differs.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string ReadServiceDisplayName(StoreService service) => service.displayName;
        internal static void BindServiceNames()
        {
            if (Settings.Disabled.Contains("service_names"))
                return;
            findService = (Func<string, StoreService>)Delegate.CreateDelegate(typeof(Func<string, StoreService>),
                Shapes.ServiceFind);

        }
    }
}
