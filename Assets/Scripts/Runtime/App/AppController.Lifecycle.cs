namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private void OnApplicationPause(bool value)
        {
            if (paused == value) return;
            bool wasForeground = focused && !paused;
            paused = value;
            ApplyForegroundChange(wasForeground, activityPaused: value);
        }

        private void OnApplicationFocus(bool value)
        {
            if (focused == value) return;
            bool wasForeground = focused && !paused;
            focused = value;
            ApplyForegroundChange(wasForeground, false);
        }

        private void ApplyForegroundChange(bool wasForeground, bool activityPaused)
        {
            bool foreground = focused && !paused;
            bool pageHandled = false;
            // The landscape session distinguishes loss of input from pausing its Activity.
            if (activePage == Page.GoldMiner)
            {
                goldMinerPage?.SetForeground(focused, paused);
                pageHandled = true;
            }
            // A native IME can deliver further edits after focus(false). Its Activity pause owns
            // keyboard dismissal and must persist the resulting text even if focus changed first.
            if (activityPaused && activePage == Page.Feihualing)
            {
                feihualingPage?.PauseForBackground();
                pageHandled = true;
            }
            else if (activityPaused && activePage == Page.Idiom)
            {
                idiomPage?.PauseForBackground();
                Checkpoint(activePage);
                pageHandled = true;
            }
            if (foreground == wasForeground)
            {
                if (!foreground) RetryPendingCheckpoints(pageHandled);
                return;
            }
            pageHandled |= UpdatePageForeground(losingFocusOrPausing: !foreground);
            if (foreground) { CheckEndState(); return; }
            ResetBackExitConfirmation();
            if (!pageHandled && activePage != Page.Idiom && activePage != Page.Feihualing)
            {
                StopAnimation();
                pageHandled = activePage == Page.Dino; // Dino.Suspend commits its own checkpoint.
            }
            feedback?.Stop();
            if (pageHandled) RememberFailedCheckpoint(activePage);
            else Checkpoint(activePage);
            RetryOtherCheckpoints(activePage);
        }

        private bool UpdatePageForeground(bool losingFocusOrPausing)
        {
            bool foreground = !paused && focused;

            if (losingFocusOrPausing && (activePage == Page.Minesweeper || activePage == Page.Gomoku ||
                activePage == Page.HappyBall || activePage == Page.Sokoban || activePage == Page.SlidingPuzzle ||
                activePage == Page.Tetris || activePage == Page.FlappyBird || activePage == Page.LinkMatch ||
                activePage == Page.AircraftFire || activePage == Page.Snake)) CloseModal();
            switch (activePage)
            {
                case Page.Zuma: zumaPage?.HostActivity(foreground); break;
                case Page.ClassicBoards:
                    if (losingFocusOrPausing) CloseModal();
                    boardPage?.SetForeground(foreground);
                    break;
                case Page.AircraftFire: aircraftFirePage?.SetForeground(foreground); break;
                case Page.Tetris: tetrisPage?.SetForeground(foreground); break;
                case Page.FlappyBird: flappyBirdPage?.SetForeground(foreground); break;
                case Page.HappyBall: happyBallPage?.SetForeground(foreground); break;
                case Page.Minesweeper: minesweeperPage?.SetForeground(foreground); break;
                case Page.Snake: snakePage?.SetForeground(foreground); break;
                case Page.Sokoban: sokobanPage?.SetForeground(foreground); break;
                case Page.SlidingPuzzle: slidingPuzzlePage?.SetForeground(foreground); break;
                case Page.LinkMatch: linkMatchPage?.SetForeground(foreground); break;
                case Page.Gomoku: gomokuPage?.SetForeground(foreground); break;
                case Page.Sudoku: sudokuPage?.SetForeground(foreground); break;
                default: return false;
            }
            return true;
        }

        private void OnDestroy()
        {
            ResetBackExitConfirmation();
            ReleaseAircraftFire();
            ReleaseLevelDevilLauncher();
            ReleaseBombItLauncher();
            ReleaseCutTheRopeLauncher();
            ReleaseZhaoyunAdouLauncher();
            if (flappyLobbySprite != null) Destroy(flappyLobbySprite);
        }

        private void OnApplicationQuit()
        {
            if (!paused) OnApplicationPause(true);
            else RetryPendingCheckpoints(false);
        }
    }
}
