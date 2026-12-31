"""TASK-112 synthetic compatibility oracle. No host probes or user paths."""
from pathlib import Path

FIXTURE = Path(__file__).with_name("matrix.txt")
# Classified observations only. Recovery tokens describe UI choices, never actions.
WEB = {
    "selected": ("connected", "keep"),
    "idle_poll": ("connected", "keep"),
    "single": ("select", "choose"),
    "multiple": ("select", "choose"),
    "none": ("empty", "rescan"),
    "relative": ("unavailable", "pick_logs"),
    "unc": ("unavailable", "pick_logs"),
    "traversal": ("unavailable", "pick_logs"),
    "root_link": ("unavailable", "pick_logs"),
    "root_file": ("unavailable", "pick_logs"),
    "root_missing": ("unavailable", "pick_logs"),
    "root_denied": ("unavailable", "check_read"),
    "open_denied": ("stale", "rescan"),
    "replaced_before_open": ("stale", "rescan"),
    "rotated": ("disconnected", "reset_once"),
    "truncated": ("disconnected", "reset_once"),
    "lost_read": ("disconnected", "reset_once"),
    "swapped_link": ("disconnected", "reset_once"),
}
WORKER = {
    "local_x64": ("candidate", "keep"),
    "missing": ("unavailable", "pick_worker"),
    "directory": ("invalid", "pick_worker"),
    "relative": ("invalid", "pick_worker"),
    "linked": ("invalid", "pick_worker"),
    "exec_denied": ("unavailable", "check_exec"),
    "wrong_arch": ("unsupported", "check_build"),
}
PROTOCOL = {
    "resident066": ("matched", "keep"),
    "oneshot": ("unsupported", "check_build"),
    "unknown": ("unsupported", "check_build"),
    "future": ("unsupported", "check_build"),
}
WEIGHTS = {
    "four_match": ("matched", "keep"),
    "missing": ("unavailable", "check_package"),
    "denied": ("unavailable", "check_package"),
    "unknown": ("unverified", "check_package"),
    "wrong_model": ("unsupported", "check_package"),
}
AXES = WEB, WORKER, PROTOCOL, WEIGHTS


def evaluate(*inputs):
    if len(inputs) != len(AXES) or any(
        type(value) is not str or value not in axis
        for axis, value in zip(AXES, inputs)
    ):
        raise ValueError("invalid synthetic metadata")
    web, worker, protocol, weights = (
        axis[value] for axis, value in zip(AXES, inputs)
    )
    local = (worker[0], protocol[0], weights[0]) == ("candidate", "matched", "matched")
    return (*web, *worker, *protocol, *weights, "eligible" if local else "blocked",
            "web_off")


HEADER = ("# log worker protocol weights   log_state recovery   worker_state recovery   "
          "protocol_state recovery   weights_state recovery   local_precheck web_inference")


def validate(data):
    seen = set()
    for number, line in enumerate(data.splitlines(), 1):
        if not line or (number == 1 and line == HEADER):
            continue
        fields = line.split()
        inputs = tuple(fields[:4])
        try:
            expected = evaluate(*inputs)
        except ValueError:
            raise ValueError(f"line {number}: invalid metadata") from None
        if inputs in seen or tuple(fields[4:]) != expected:
            raise ValueError(f"line {number}: duplicate or inconsistent case")
        seen.add(inputs)
    baseline = ("selected", "local_x64", "resident066", "four_match")
    required = {baseline[:i] + (key,) + baseline[i+1:]
                for i, axis in enumerate(AXES) for key in axis}
    required.add(("rotated", "exec_denied", "unknown", "missing"))
    if not required <= seen:
        raise ValueError("missing mandatory case")
    return len(seen)


if __name__ == "__main__":
    print("OK", validate(FIXTURE.read_text(encoding="utf-8")), "cases")
