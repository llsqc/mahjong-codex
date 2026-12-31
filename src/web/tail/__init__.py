"""Read one explicitly selected ordinary inspector file. No directory discovery."""
import hashlib
import os
from pathlib import Path
import stat

from ._schema import project

__all__ = ["Tail"]
_LIMIT = 64 * 1024
_DENIED = {"sensitive", "user data", "browser", "webview2", "ebwebview",
           "chrome", "chromium", "firefox", "edge", "profiles", "cookies",
           "network", "local storage", "session storage", "indexeddb"}


def _path(value):
    path = Path(value)
    if path.anchor and (not path.is_absolute() or path.anchor.startswith("\\\\")):
        raise ValueError("path")
    path = path.absolute()
    parts = path.parts[1:]
    if (path.name != "inspector.jsonl" or len(parts) < 3
            or parts[-3].casefold() != "logs"
            or any(p.casefold() in _DENIED or p.rstrip(". ") != p
                   or ":" in p or "\0" in p or "~" in p for p in parts)):
        raise ValueError("path")
    return path


def _check(path):
    for parent in (*reversed(path.parents), path):
        info = parent.lstat()
        if (stat.S_ISLNK(info.st_mode) or
                getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT):
            raise ValueError("path")
    if not stat.S_ISREG(info.st_mode) or info.st_nlink != 1 or not info.st_ino:
        raise ValueError("path")
    return info


def _read(file, length):
    data = file.read(length)
    if len(data) != length:
        raise OSError("short")
    return data


def _anchor(file, size):
    # Detect truncate-and-regrow even when the new EOF has passed the old one.
    count = min(size, 4096)
    file.seek(size - count)
    return hashlib.sha256(_read(file, count)).digest()


class Tail:
    def __init__(self, path):
        self._path = _path(path)
        self._closed = False
        self._epoch = 1
        self._seq = 0
        self._lost = False
        self._initial_failure = False
        self._clear()
        try:
            self._scan(None, [])
        except OSError:
            self._initial_failure = True
            self._clear()

    def _clear(self):
        self._source = None
        self._offset = self._history = 0
        self._pending = bytearray()
        self._skip = False
        self._seat = None

    def _row(self, now, live, data):
        self._seq += 1
        return dict(kind=data.get("kind", "reset"), epoch=self._epoch, seq=self._seq,
                    seen=now, live=live, data=data)

    def _reset(self, now, reason):
        self._epoch += 1
        self._seq = 0
        self._seat = None
        return self._row(now, False, {"reason": reason})

    def _feed(self, block, now, rows):
        pos = 0
        while pos < len(block):
            end = block.find(b"\n", pos)
            stop = len(block) if end < 0 else end
            live = self._offset - len(self._pending) >= self._history
            if not self._skip:
                if len(self._pending) + stop - pos > _LIMIT:
                    self._pending.clear()
                    self._skip = True
                    rows.append(self._reset(now, "oversize"))
                else:
                    self._pending.extend(block[pos:stop])
            self._offset += stop - pos + (end >= 0)
            if end < 0:
                return
            pos = end + 1
            if self._skip:
                self._skip = False
                continue
            try:
                data, self._seat = project(self._pending, self._seat)
            except (ValueError, KeyError, TypeError, RecursionError, OverflowError):
                rows.append(self._reset(now, "invalid"))
            else:
                if data is not None:
                    rows.append(self._row(now, live, data))
            finally:
                self._pending.clear()

    def _scan(self, now, rows):
        before = _check(self._path)
        with self._path.open("rb", buffering=0) as file:
            info = os.fstat(file.fileno())
            if not os.path.samestat(before, info) or info.st_nlink != 1:
                raise OSError("changed")
            size = info.st_size
            if self._source is not None:
                previous, digest = self._source
                if not os.path.samestat(previous, info):
                    reason = "replaced"
                elif size < previous.st_size or _anchor(file, previous.st_size) != digest:
                    reason = "truncated"
                else:
                    reason = None
                if reason:
                    self._clear()
                    rows.append(self._reset(now, reason))
            if self._source is None:
                self._history = size
            digest = _anchor(file, size)
            if now is not None:
                file.seek(self._offset)
                while self._offset < size:
                    self._feed(_read(file, min(_LIMIT, size - self._offset)), now, rows)
                if not os.path.samestat(info, _check(self._path)) or _anchor(file, size) != digest:
                    raise OSError("changed")
            self._source = info, digest

    def poll(self, *, now):
        if self._closed:
            return []
        if now is None:
            raise ValueError("clock")
        rows = []
        epoch = self._epoch
        if self._initial_failure:
            self._initial_failure = False
            rows.append(self._reset(now, "unreadable"))
        try:
            self._scan(now, rows)
        except (OSError, ValueError):
            # Never publish a partially read batch. Recovery starts with history.
            self._clear()
            self._epoch = epoch
            if self._lost:
                return []
            self._lost = True
            return [self._reset(now, "unreadable")]
        self._lost = False
        return rows

    def close(self):
        self._closed = True
        self._clear()
