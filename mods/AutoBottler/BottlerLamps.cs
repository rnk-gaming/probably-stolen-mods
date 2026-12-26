using System;
using System.Collections;
using LocalMods;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AutoBottler
{
    internal sealed class BottlerLamps
    {
        private const int PicturesPerSecond = 6, FrameCount = 4, Repeats = 3;
        private const double MaxLoopAge = 3;
        internal static Func<IEnumerator, bool> Start = routine =>
            (object)ModHelper.StartCoroutine(BottlerMod.Id, routine) != null;
        internal static Func<int> Scene = () => SceneManager.GetActiveScene().handle;
        internal static Func<double> Clock = () => Time.realtimeSinceStartupAsDouble;
        internal static Func<GameItem, bool> Alive = item =>
            !(item is GameItemElement element) || !element.IsDestroyed();

        private readonly GameItem item;
        private readonly BottlerRun run;
        private readonly Func<bool> canRun;
        private readonly Sprite dark;
        private readonly Action<Stop, Stop> refreshWindow;
        private Sprite idle, frame;
        private Sprite[] frames;
        private object animation;
        private int animationScene;
        private double animationDeadline;
        private bool refreshing;

        internal BottlerLamps(GameItem item, Sprite dark, BottlerRun run, Func<bool> canRun,
            Action<Stop, Stop> refreshWindow = null)
        {
            this.item = item;
            this.dark = idle = dark;
            this.run = run;
            this.canRun = canRun;
            this.refreshWindow = refreshWindow;
        }

        internal void Refresh()
        {
            if (run.IsRunning || refreshing)
                return;
            refreshing = true;
            try
            {
                var readiness = FaultGuard.Run<(Stop Reason, Stop Printer)?>("checking the Auto Bottler readiness",
                    () => canRun() ? run.Readiness() : null,
                    (Stop.Fault, Stop.NoBottles), BottlerPicture.Fault);
                if (readiness is { } status && refreshWindow != null)
                    BottlerMod.Guard("refreshing the Auto Bottler window",
                        () => refreshWindow(status.Reason, status.Printer));
                if (dark is not null)
                {
                    if (!readiness.HasValue)
                        End(animation, false);
                    idle = readiness?.Reason == Stop.None ? FaultGuard.Run("loading the Auto Bottler ready picture",
                        () => BottlerPicture.Get(BottlerPicture.Key + "_ready"), dark, BottlerPicture.Fault) : dark;
                    Paint(onlyIdle: true);
                }
            }
            finally
            {
                refreshing = false;
            }
        }

        internal void AfterRun(bool night, RunResult result)
        {
            Refresh();
            if (dark is not null && !night && result.Started > 0)
                FaultGuard.Run("starting the Auto Bottler animation", Begin, BottlerPicture.Fault);
        }

        internal bool Draw() => dark is not null && Paint(onlyIdle: false);

        private bool Paint(bool onlyIdle) => FaultGuard.Run("drawing the Auto Bottler lamps", () =>
        {
            // The coroutine host can stop without giving the iterator another step.
            if (animation != null && !CanAnimate())
                End(animation, false);
            if (!onlyIdle || animation == null)
                BottlerPicture.Paint(item, frame ?? idle);
            return true;
        }, false, BottlerPicture.Fault);

        private bool CanAnimate() => BottlerMod.Enabled && Scene() == animationScene && Clock() <= animationDeadline;

        private void Begin()
        {
            if (!BottlerMod.Enabled || !Alive(item))
                return;
            frames ??= LoadFrames();
            animationScene = Scene();
            animationDeadline = Clock() + MaxLoopAge;
            var token = new object();
            animation = token;
            bool started = false;
            try
            {
                started = Start(Animate(new WeakReference<BottlerLamps>(this), token));
                if (!started)
                    throw new InvalidOperationException("The Auto Bottler coroutine did not start.");
            }
            finally
            {
                if (!started)
                    End(token, true);
            }
        }

        private static Sprite[] LoadFrames()
        {
            var pictures = new Sprite[FrameCount];
            for (int i = 0; i < pictures.Length; i++)
                pictures[i] = BottlerPicture.Get(BottlerPicture.Key + "_run_" + (i + 1));
            return pictures;
        }

        // Keep the strong reference in Advance, outside the iterator's suspended state.
        private static IEnumerator Animate(WeakReference<BottlerLamps> target, object token)
        {
            var wait = new WaitForSecondsRealtime(1f / PicturesPerSecond);
            for (int i = 0; Advance(target, token, i); i++)
                yield return wait;
        }

        private static bool Advance(WeakReference<BottlerLamps> target, object token, int index)
        {
            if (!target.TryGetTarget(out var lamps) || lamps.animation != token)
                return false;
            bool alive = false;
            try
            {
                alive = Alive(lamps.item);
                if (alive && index < FrameCount * Repeats)
                {
                    lamps.frame = lamps.frames[index % FrameCount];
                    if (lamps.Draw() && lamps.animation == token)
                        return true;
                }
            }
            catch (Exception error)
            {
                BottlerMod.Fault("advancing the Auto Bottler animation", error);
            }
            lamps.End(token, alive);
            return false;
        }

        private void End(object token, bool draw)
        {
            if (animation != token)
                return;
            animation = null;
            frame = null;
            if (draw)
                Draw();
        }
    }
}
