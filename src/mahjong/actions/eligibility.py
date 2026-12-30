"""Bridge for verified scoring events under the supported four-player profile."""
from src.mahjong.scoring import Events, has_yaku
from . import Eligibility


def scoring_eligibility(events: Events | None) -> Eligibility:
    """Bind the current decision's verified event flags. Do not guess missing flags."""
    def eligible(state, window, action):
        if events is None:
            return None
        if window.phase in ("ankan", "kakan") and not events.kan_win:
            return None
        if window.phase == "discard" and events.kan_win:
            return None
        return has_yaku(state, action, events)
    return eligible
