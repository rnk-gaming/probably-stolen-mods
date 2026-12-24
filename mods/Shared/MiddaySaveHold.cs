using System;
using System.Reflection;

namespace LocalMods
{
    // Each instance owns one game block and one recovery episode. An expired episode
    // can still recover its items, but cannot keep renewing the block.
    internal sealed class MiddaySaveHold
    {
        internal const float Duration = 30f;
        private static readonly Lazy<(Action<string, string> Set, Func<string, bool> Clear)> Api =
            new Lazy<(Action<string, string>, Func<string, bool>)>(() => Bind(
                typeof(AutosaveHelper).GetMethod("SetModBlock", new[] { typeof(string), typeof(string) }),
                typeof(AutosaveHelper).GetMethod("ClearModBlock", new[] { typeof(string) })));

        private readonly string id, waitText, releaseText;
        private readonly Action<string> notice;
        private readonly Action<string, Exception> fault;
        private float deadline;
        private bool started, releasing;
        private int failures;
        internal bool Blocked { get; private set; }

        internal MiddaySaveHold(string id, string waitText, string releaseText, Action<string> notice,
            Action<string, Exception> fault)
        {
            this.id = id;
            this.waitText = waitText;
            this.releaseText = releaseText;
            this.notice = notice;
            this.fault = fault;
        }

        internal static (Action<string, string> Set, Func<string, bool> Clear) Bind(MethodInfo set, MethodInfo clear)
        {
            Type owner = typeof(AutosaveHelper);
            if (!MemberShape.DeclaredMethod(set, owner, "SetModBlock", true, typeof(void),
                    typeof(string), typeof(string))
                || !MemberShape.DeclaredMethod(clear, owner, "ClearModBlock", true, typeof(bool), typeof(string)))
                return default;
            return ((Action<string, string>)set.CreateDelegate(typeof(Action<string, string>)),
                (Func<string, bool>)clear.CreateDelegate(typeof(Func<string, bool>)));
        }

        internal void Start(float now)
        {
            if (started || Blocked)
                return;
            started = true;
            try
            {
                var (set, _) = Api.Value;
                if (set == null)
                    throw new InvalidOperationException("Game shape differs; the recovery hold is unavailable.");
                string message = TextTable.Get(waitText);
                set(id, message);
                Blocked = true;
                deadline = now + Duration;
                Show(message);
            }
            catch (Exception error)
            {
                fault("starting a midday save hold", error);
            }
        }

        internal void Tick(float now)
        {
            if (Blocked && (releasing || now >= deadline))
                Release(warn: true);
        }

        internal void Failed()
        {
            if (Blocked && ++failures >= 2)
                Release(warn: true);
        }

        internal void Healthy() => failures = 0;

        internal void Reset()
        {
            Release(warn: false);
            started = false;
            failures = 0;
        }

        private void Release(bool warn)
        {
            if (!Blocked)
                return;
            releasing = true;
            try
            {
                Api.Value.Clear(id);
                Blocked = releasing = false;
                if (warn)
                    ShowRelease();
            }
            catch (Exception error)
            {
                fault("clearing a midday save hold", error);
            }
        }

        private void ShowRelease() => FaultGuard.Run("showing a recovery warning",
            () => notice(TextTable.Get(releaseText)), fault);

        private void Show(string message) =>
            FaultGuard.Run("showing a midday save hold", message, notice, fault);
    }
}
