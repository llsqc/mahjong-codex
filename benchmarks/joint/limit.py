"""One batch only. A partial or empty ledger permanently closes the batch."""
import json
import os
from pathlib import Path
from threading import Lock

from src.codex_client.client import DecisionClient, Failure
from src.decision.pipeline import FORMATS

ROOT = Path(r"D:\tools\MahjongCopilot\MahjongCodex\.worktrees\joint")
LEDGER = ROOT / "scratch" / "TASK-070.jsonl"
WORKER = ROOT.parents[1] / "scratch/target/debug/akagi-worker.exe"


class Ledger:
    def __init__(self):
        if (Path(__file__).resolve().parents[2] != ROOT or Path.cwd() != ROOT
                or LEDGER.resolve() != LEDGER):
            raise Failure("wrong_tree")
        LEDGER.parent.mkdir(exist_ok=True)
        self.file = LEDGER.open("xb")
        self.lock = Lock()
        self.reserved = set()
        self.sent = set()

    def record(self, **event):
        data = (json.dumps(event) + "\n").encode("ascii")
        if self.file.write(data) != len(data):
            raise OSError("ledger")
        self.file.flush()
        os.fsync(self.file.fileno())

    def reserve(self, fmt):
        with self.lock:
            if fmt not in FORMATS or fmt in self.reserved or len(self.reserved) >= 2:
                raise Failure("blocked")
            self.reserved.add(fmt)
            self.record(reserve=fmt)


class LimitedClient(DecisionClient):
    """022 single-flight peer. Guard the actual RPC, including on reconnect."""
    def __init__(self, ledger):
        super().__init__()
        self._command.extend(["--forced-login-method", "chatgpt"])
        self.ledger = ledger

    def _connect(self, stage, guard, deadline):
        super()._connect(stage, guard, deadline)
        peer = self._peer
        send = peer.send

        def guarded(method, params=None):
            if method != "turn/start":
                return send(method, params)
            peer.guard()
            data = json.loads(params["input"][0]["text"])
            fmt = data["state"]["match_format"]
            if (fmt not in FORMATS or data["decision_id"] != data["akagi"]["decision_id"]
                    or not data["decision_id"].startswith(fmt + "-joint/")):
                raise Failure("invalid_request")
            self.ledger.reserve(fmt)
            send(method, params)  # 022 checks cancellation and deadline again after fsync
            self.ledger.sent.add(fmt)
            self.ledger.record(enqueued=fmt)

        peer.send = guarded
