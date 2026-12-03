"""Guard game-only device input and screenshots when a phone changes foreground apps."""
import re


def require_game_foreground(shell, package):
    activity = shell("dumpsys activity activities | grep -E "
                     "'topResumedActivity=ActivityRecord|mResumedActivity[:=] *ActivityRecord' | sed -n '1p'")
    if not re.search(r"\s" + re.escape(package) + r"/", activity):
        raise RuntimeError("Game is no longer the foreground activity. Stopped device input and screen capture.")
