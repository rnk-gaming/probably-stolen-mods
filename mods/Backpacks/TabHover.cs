using System;
using System.Collections;
using System.Collections.Generic;
using LocalMods;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Backpacks
{
    internal readonly struct TabHoverTarget
    {
        internal readonly object Strip;
        internal readonly int Index;
        internal readonly object Grid;
        internal TabHoverTarget(object strip, int index) : this(strip, index, null)
        {
        }
        internal TabHoverTarget(object strip, int index, object grid)
        {
            Strip = strip;
            Index = index;
            Grid = grid;
        }
    }

    internal static partial class TabHover
    {
        internal const string SettingKey = "tab_hover";
        internal const bool Default = true;
        internal static bool Active, Running, Failed;
        internal static Func<bool> Dragging = ReadDragging, Enabled = () => Backpacks.Switch(SettingKey),
            Shape = GameShape;
        internal static Func<double> Clock = () => Time.unscaledTimeAsDouble;
        internal static Func<int> FrameNumber = () => Time.frameCount;
        internal static Func<TabHoverTarget> UnderPointer = () => FindTab(Input.mousePosition);
        internal static Func<object, bool> Alive = strip => (MachineryTabs)strip != null;
        internal static Func<object, int> Selected = strip => ((MachineryTabs)strip).selected;
        internal static Action<object, int> Select = (strip, index) => ((MachineryTabs)strip).Select(index, true);
        internal static Action<Exception> Report = error => Storage.Fault("tab hover", error);
        internal static Func<IEnumerator, Coroutine> Start = routine => ModHelper.StartCoroutine(Texts.ModId, routine);
        internal static Action Stop = () => ModHelper.StopAllCoroutines(Texts.ModId);
        private static readonly Func<object, int, object> Inventory = (strip,
            index) => ((MachineryTabs)strip).GetTabInventory(index);
        private static readonly TabHoverRule Rule = new TabHoverRule();
        private static readonly List<RaycastResult> Hits = new List<RaycastResult>(64);
        private static PointerEventData pointer;
        private static EventSystem pointerSystem;
        private static bool checkedShape, wasDragging;
        private static int faults;
        private static int lastFrame;
        private static Coroutine handle;

        private static bool ReadDragging() =>
            (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem)
            || (ItemMultiSelectHandler.current != null && ItemMultiSelectHandler.current.IsGroupDragging);

        internal static int FindIndex(object strip, object grid, int count, Func<object, int, object> inventory)
        {
            if (grid == null)
                return -1;
            for (int i = 0; i < count; i++)
                if (ReferenceEquals(grid, inventory(strip, i)))
                    return i;
            return -1;
        }

        internal static TabHoverTarget FindTab(Vector2 screenPosition)
        {
            EventSystem system = EventSystem.current;
            if (system == null)
                return default;
            if (!ReferenceEquals(pointerSystem, system))
            {
                pointerSystem = system;
                pointer = new PointerEventData(system);
            }
            pointer.position = screenPosition;
            Hits.Clear();
            try
            {
                system.RaycastAll(pointer, Hits);
                // Pass over dragged pictures. There is no cheap game API to tell them
                // from another window, so a window over the strip does not block hover.
                for (int i = 0; i < Hits.Count; i++)
                {
                    GameObject hit = Hits[i].gameObject;
                    if (hit == null)
                        continue;
                    TreeNodeRender node = hit.GetComponent<TreeNodeRender>();
                    if (node == null)
                        continue;
                    MachineryTabs strip = node.FindParentElement<MachineryTabs>();
                    if (strip == null)
                        continue;
                    GameInventory grid = strip.GetTabInventory(node);
                    if (grid == null)
                        continue;
                    int index = FindIndex(strip, grid, strip.count, Inventory);
                    // Stop at the first actual tab, even if its grid is inconsistent.
                    return index < 0 ? default : new TabHoverTarget(strip, index, grid);
                }
                return default;
            }
            finally
            {
                Hits.Clear();
            }
        }

        private static void Fail(Exception error)
        {
            if (Failed)
                return;
            Failed = ++faults >= 3;
            Rule.Reset();
            if (faults != 1)
                return;
            TabDragRules.Report(Report, error);
        }

        internal static void Frame()
        {
            if (!Active || Failed)
                return;
            try
            {
                lastFrame = FrameNumber();
                if (!Dragging())
                {
                    if (wasDragging)
                    {
                        Rule.Reset();
                        wasDragging = false;
                    }
                    return;
                }
                wasDragging = true;
                if (!Enabled())
                {
                    Rule.Reset();
                    return;
                }
                TabHoverTarget target = UnderPointer();
                if (target.Strip != null && !Alive(target.Strip))
                {
                    Rule.Reset();
                    return;
                }
                if (Rule.Tick(Clock(), true, target.Strip, target.Index,
                    target.Strip == null ? -1 : Selected(target.Strip)))
                {
                    if (Alive(target.Strip))
                        Select(target.Strip, target.Index);
                    else
                        Rule.Reset();
                }
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }
        internal static void Enable()
        {
            Active = true;
            ModHook.OnModAssetsLoaded -= AssetsLoaded;
            ModHook.OnModAssetsLoaded += AssetsLoaded;
            ModHook.OnGameLoadedEarly -= Loaded;
            ModHook.OnGameLoadedEarly += Loaded;
        }
        internal static void Disable()
        {
            Active = false;
            ModHook.OnModAssetsLoaded -= AssetsLoaded;
            ModHook.OnGameLoadedEarly -= Loaded;
            Rule.Reset();
            wasDragging = false;
            pointer = null;
            pointerSystem = null;
            Hits.Clear();
            try
            {
                if ((object)handle != null)
                    Stop();
            }
            catch (Exception error)
            {
                Fail(error);
            }
            finally
            {
                Running = false;
                handle = null;
            }
        }
        internal static void AssetsLoaded(LoadedMod mod)
        {
            try
            {
                if (mod?.Manifest?.ID == Texts.ModId)
                    EnsureLoop();
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }
        internal static void Loaded()
        {
            Rule.Reset();
            wasDragging = false;
            EnsureLoop();
        }
        internal static void EnsureLoop()
        {
            if (!Active || Failed)
                return;
            try
            {
                int frame = FrameNumber();
                if (Running && (lastFrame == frame || lastFrame == unchecked(frame - 1)))
                    return;
                if ((object)handle != null)
                {
                    Stop();
                    handle = null;
                    Running = false;
                }
                if (!checkedShape)
                {
                    if (!Shape())
                        throw new InvalidOperationException(
                            "game API shape differs; compartment tab hover is disabled");
                    checkedShape = true;
                }
                handle = Start(Loop());
                Running = (object)handle != null;
                if (!Running)
                    throw new InvalidOperationException("compartment tab hover coroutine did not start");
                // Covers registration before Unity has advanced the iterator once.
                lastFrame = frame;
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }
        private static IEnumerator Loop()
        {
            try
            {
                while (Active && !Failed)
                {
                    Frame();
                    yield return null;
                }
            }
            finally
            {
                Running = false;
                handle = null;
            }
        }
    }
}
