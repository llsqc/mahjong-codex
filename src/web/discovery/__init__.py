"""Explicit local logs directory, one selection per stream. Single owner only."""
from dataclasses import dataclass
import os
from pathlib import Path, PureWindowsPath
import stat

from src.web.tail import Tail

__all__ = ["Candidate", "Discovery"]

_FILE = "inspector.jsonl"
_DENIED = {
    "sensitive", "user data", "browser", "webview2", "ebwebview", "chrome",
    "chromium", "firefox", "edge", "profiles", "cookies", "network",
    "local storage", "session storage", "indexeddb", "history", "majsoul",
    "webview", "profile", "cache", "credentials", "login data", "default",
}


def _safe(part):
    if (part.casefold() in _DENIED or part.rstrip(". ") != part
            or any(c in '<>:"/\\|?*~' or ord(c) < 32 for c in part)):
        return False
    if hasattr(os.path, "isreserved"):
        return not os.path.isreserved(part)
    return not PureWindowsPath(part).is_reserved()


def _identity(info):
    # Windows can reuse file indices after deletion. Include creation time there.
    birth = getattr(info, "st_birthtime_ns", None)
    if birth is None and os.name == "nt":
        birth = info.st_ctime_ns
    return info.st_dev, info.st_ino, birth


def _directories(path, expected=()):
    ids = []
    for parent in (*reversed(path.parents), path):
        info = parent.lstat()
        if (not stat.S_ISDIR(info.st_mode) or
                getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT):
            raise ValueError
        if len(ids) < len(expected) and _identity(info) != expected[len(ids)]:
            raise ValueError
        ids.append(_identity(info))
    return tuple(ids)


def _inspect(path, expected=()):
    parents = _directories(path.parent, expected)
    info = path.lstat()
    if (not stat.S_ISREG(info.st_mode) or info.st_nlink != 1 or not info.st_ino
            or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT):
        raise ValueError
    return parents + (_identity(info),), info


@dataclass(frozen=True, slots=True, eq=False)
class Candidate:
    """Local display metadata. Only the current scan's actual objects select."""
    number: int
    modified_ns: int
    size: int


class Discovery:
    """Scan, connect(candidate), then pass this object as tail to a fresh Flow."""

    def __init__(self, logs_dir):
        self._root = logs_dir
        self._choices = {}
        self._tail = None
        self._epoch = 1
        self._status = "idle"

    @property
    def status(self):
        return self._status

    def scan(self) -> tuple[Candidate, ...]:
        if self._status in ("connected", "closed", "disconnected"):
            return ()
        self._choices.clear()
        try:
            root = Path(self._root)
            if (not root.is_absolute() or root.anchor.startswith(("\\", "//"))
                    or root.name.casefold() != "logs"
                    or not all(map(_safe, root.parts[1:]))):
                raise ValueError
            base = _directories(root)
            for session in sorted(root.iterdir()):
                if not _safe(session.name):
                    continue
                path = session / _FILE
                try:
                    identity, info = _inspect(path, base)
                except (OSError, ValueError):
                    continue
                choice = Candidate(len(self._choices) + 1, info.st_mtime_ns, info.st_size)
                self._choices[choice] = path, identity
            if _directories(root, base) != base:
                raise ValueError
        except (OSError, ValueError, TypeError):
            self._choices.clear()
            self._status = "unavailable"
            return ()
        self._status = "select" if self._choices else "empty"
        return tuple(self._choices)

    def local_name(self, choice: Candidate) -> str:
        """For an explicit local picker only. Never include in diagnostics."""
        if type(choice) is not Candidate or choice not in self._choices:
            raise ValueError("invalid_selection")
        return self._choices[choice][0].parent.name

    def _verify(self):
        if _inspect(self._path, self._identity)[0] != self._identity:
            raise ValueError

    def connect(self, choice: Candidate) -> bool:
        if type(choice) is not Candidate or choice not in self._choices:
            return False
        self._path, self._identity = self._choices[choice]
        self._choices.clear()
        try:
            self._verify()
            # Tail defers initial open failures to poll. Check read access now,
            # without consuming any history or changing Tail's live boundary.
            with self._path.open("rb", buffering=0) as handle:
                info = os.fstat(handle.fileno())
                if info.st_nlink != 1 or _identity(info) != self._identity[-1]:
                    raise ValueError
            self._tail = Tail(self._path)
            self._verify()
        except (OSError, ValueError):
            self.close()
            self._status = "stale"
            return False
        self._status = "connected"
        return True

    def poll(self, *, now):
        if self._tail is None:
            return []
        if now is None:
            raise ValueError("clock")
        try:
            self._verify()
            rows = self._tail.poll(now=now)
            self._verify()
            for row in rows:
                if (row["kind"] == "reset" and row["data"]["reason"]
                        in ("replaced", "truncated", "unreadable")):
                    raise ValueError
        except (OSError, ValueError):
            # Discard the entire batch and retire any downstream decision window.
            self.close()
            self._status = "disconnected"
            return [dict(kind="reset", epoch=self._epoch + 1, seq=1, seen=now,
                         live=False, data={"reason": "disconnected"})]
        if rows:
            self._epoch = rows[-1]["epoch"]
        return rows

    def close(self):
        if self._tail is not None:
            self._tail.close()
            self._tail = None
        self._choices.clear()
        self._status = "closed"
