using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal sealed class Filter
    {
        internal string Id;
        internal decimal Durability, Maximum, WearCarry;
        internal int Size = 22;
        internal bool WaterFilter = true;

        internal Filter(string id, decimal durability, decimal maximum = 400, int size = 22)
        {
            Id = id;
            Durability = durability;
            Maximum = maximum;
            Size = size;
        }
    }

    internal sealed class Equipment
    {
        internal int Level = 1;
        internal Filter Prefilter;
        internal readonly List<Filter> Filters = new List<Filter>();
        internal bool UV, StorageUpgrades;
        internal long Regenerant, Chlorine;
        internal decimal RegenerantCarry, ChlorineCarry;
        internal readonly Dictionary<string, Dictionary<string, long>> Tanks =
            new Dictionary<string, Dictionary<string, long>>();
        internal readonly Dictionary<string, int> TankSteps = new Dictionary<string, int>();
    }

    internal sealed class Treatment
    {
        internal Dictionary<string, long> Output = new Dictionary<string, long>();
        internal Dictionary<string, long> Removed = new Dictionary<string, long>();
        internal Dictionary<string, Dictionary<string, long>> Tanks =
            new Dictionary<string, Dictionary<string, long>>();
        internal readonly Dictionary<int, decimal> FilterWear = new Dictionary<int, decimal>();
        internal decimal PrefilterWear, PrefilterCarry, RegenerantCarry, ChlorineCarry;
        internal long PrefilterUnits;
        internal readonly Dictionary<int, decimal> FilterCarry = new Dictionary<int, decimal>();
        internal readonly Dictionary<int, long> FilterUnits = new Dictionary<int, long>();
        internal long RegenerantUsed, ChlorineUsed, WaterMade, SludgeDrained;
        internal bool Valid;
        internal string Fault;
    }
}
