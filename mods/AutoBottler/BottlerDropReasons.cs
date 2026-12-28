using System.Collections.Generic;
using LocalMods;

namespace AutoBottler
{
    internal sealed partial class BottlerInventory
    {
        internal string DropReasons(GameItem item, string section)
        {
            var reasons = new List<string>();
            if (section != TextKeys.Output && (section != TextKeys.Bottles || item != bottleReturn) && !Owned(item))
                reasons.Add("the dropped item is not owned");
            if (section is TextKeys.Recipe or TextKeys.Ingredients)
                DescribeRecipe(item, section, reasons);
            else if (section == TextKeys.Printer)
                DescribePrinter(item, reasons);
            else if (section == TextKeys.Yeast)
            {
                if (!IsYeast(item))
                    reasons.Add("the Yeast section takes wine yeast");
                if (item.IsTag(LiquidContainer))
                    reasons.Add("the Yeast section does not take liquid containers");
            }
            else if (section == TextKeys.Water && !item.IsTag(LiquidContainer))
                reasons.Add("the Water section takes liquid containers");
            else if (section == TextKeys.Bottles && item != bottleReturn
                && (!item.IsTag("WINE_CONTAINER_TAG") || State(item) != 0))
                reasons.Add("the Empty bottles section takes only empty Wine Bottles");
            else if (section == TextKeys.Output && item != outputAdmission)
                reasons.Add("the Output section is filled by the Auto Bottler");
            return DropRefusals.Join(reasons);
        }

        private void DescribePrinter(GameItem item, List<string> reasons)
        {
            if (!BottlerPrinter.Available())
                reasons.Add("the Bottle Printer section is unavailable");
            if (item.identifier != PrinterId)
                reasons.Add("the Printer section takes a Bottle Printer");
            if (item.unitCount != 1)
                reasons.Add("the Printer section takes one Bottle Printer at a time");
            foreach (GameItem other in Printer.childItems)
                if (other != item)
                {
                    reasons.Add("the Printer section already holds a Bottle Printer");
                    break;
                }
        }

        private void DescribeRecipe(GameItem item, string section, List<string> reasons)
        {
            if (section == TextKeys.Recipe && IsYeast(item))
                reasons.Add("wine yeast goes in the Yeast section");
            if (item.IsTag(LiquidContainer))
                reasons.Add("recipe ingredients cannot be liquid containers");
            if (reasons.Count == 0 && RecipeRefusal(item) is string refusal)
                reasons.Add(refusal);
        }
    }
}
