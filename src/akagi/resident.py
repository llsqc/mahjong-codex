"""Opt-in local inference. Use one ResidentClient context per consumer."""
import json
import os
import subprocess
import threading
from concurrent.futures import ThreadPoolExecutor

from src.domain.core import invalid_number, unique
from . import AdapterError, WORKER, _budget, _decide, _require


def _round_trip(process, frame):
    process.stdin.write(frame)
    process.stdin.flush()
    line = process.stdout.readline(65537)
    if not line:
        raise AdapterError("unavailable")
    _require(len(line) <= 65536 and line.endswith(b"\n"))
    return line


class ResidentClient:
    """Serialize requests, including queue time in the budget. close() is final."""

    def __init__(self, worker=WORKER):
        self._command = [os.fspath(worker), "--resident"]
        self._process = None
        self._serial = 0
        self._lock = threading.Lock()
        self._closed = threading.Event()
        self._pool = ThreadPoolExecutor(max_workers=1)

    def __enter__(self):
        return self

    def __exit__(self, *exc):
        self.close()

    def _stop(self):
        process = self._process
        if process is not None:
            # Kill before closing streams: a blocked pipe may hold a buffer lock.
            if process.poll() is None:
                process.kill()
            process.wait()
            for stream in (process.stdin, process.stdout):
                try:
                    stream.close()
                except OSError:
                    pass
            self._process = None

    def close(self):
        self._closed.set()
        with self._lock:
            self._stop()
            self._pool.shutdown()

    def _exchange(self, payload, remaining):
        if self._process is None or self._process.poll() is not None:
            self._stop()
            self._process = subprocess.Popen(
                self._command, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                stderr=subprocess.DEVNULL,
                creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
            )
        self._serial += 1
        frame = b'{"serial":%d,"request":' % self._serial + payload + b'}\n'
        remaining()
        future = self._pool.submit(_round_trip, self._process, frame)
        while not future.done():
            try:
                future.result(timeout=min(remaining(), 0.02))
            except TimeoutError:
                continue
        raw = future.result()
        remaining()
        data = json.loads(raw, object_pairs_hook=unique, parse_constant=invalid_number)
        _require(type(data) is dict and set(data) == {"serial", "reply"}
                 and type(data["serial"]) is int and data["serial"] == self._serial)
        return data["reply"]

    def decide(self, prefix, decision_id, legal, *, timeout_ms=1500, cancel=None):
        """Same input and Reference as akagi.decide. Never retry a failed turn."""
        if self._closed.is_set():
            raise AdapterError("unavailable")
        remaining = _budget(timeout_ms, cancel, self._closed)
        while not self._lock.acquire(timeout=min(remaining(), 0.02)):
            pass
        try:
            return _decide(prefix, decision_id, legal, remaining, self._exchange)
        except BaseException:
            # A late or malformed response must never reach the next request.
            self._stop()
            raise
        finally:
            self._lock.release()
