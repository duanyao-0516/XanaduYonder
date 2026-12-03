using System;

namespace XanaduYonder.Runtime
{
    // Driven by unscaled time so pausing a game cannot extend the confirmation window.
    internal sealed class BackExitConfirmation
    {
        private bool pending;
        private int context;
        private double firstBackAt;

        internal bool IsPending => pending;

        internal bool TryConfirm(int currentContext, double now)
        {
            double elapsed = now - firstBackAt;
            if (pending && context == currentContext && elapsed >= 0 && elapsed < 2)
            {
                Reset();
                return true;
            }
            pending = true;
            context = currentContext;
            firstBackAt = now;
            return false;
        }

        // The local Back button keeps its destination. Android counts reaching a game's
        // menu or pause state as the first press of the same return-to-lobby gesture.
        internal static void Navigate(Func<bool> confirmExit, Action leave, Action firstStep = null)
        {
            if (confirmExit == null)
                (firstStep ?? leave)();
            else if (confirmExit())
                leave();
            else
                firstStep?.Invoke();
        }

        internal void Reset() { pending = false; }
    }
}
