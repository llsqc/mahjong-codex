"""One bounded campaign. The first pair must pass before the remaining 29."""
from collections import deque
from contextlib import ExitStack
import json
import os
from pathlib import Path
import re
import tempfile
from time import monotonic

from src.codex_client.probe import (Failure, PRO, Server, failure_code, preflight,
                                    server_command)
from src.domain import Answer
from .cases import requests, payload

MODEL = "gpt-6-luna"
LOG = Path("scratch/campaign.ndjson")


def ms(start):
    return round((monotonic() - start)*1000)


def connect(stack, row):
    cwd = stack.enter_context(tempfile.TemporaryDirectory(dir="scratch"))
    cmd = server_command("codex.exe")
    for attempt in range(2):
        server = Server(cmd, cwd)
        stack.callback(server.close)
        info = {}
        enabled = preflight(server, info)
        row.update(account=info["account"], quota=info["used_percent"])
        if not enabled:
            if MODEL not in info["models"]:
                raise Failure("model_unavailable")
            return server
        server.close()
        for name in enabled:
            if not re.fullmatch(r"[a-zA-Z0-9_-]+", name):
                raise Failure("unsafe_mcp_name")
            cmd.extend(["-c", f"mcp_servers.{name}.enabled=false"])
    raise Failure("mcp_enabled")


def quota(server, row):
    account = server.call("account/read", dict(refreshToken=False), monotonic()+20)["account"]
    if not account or account["type"] != "chatgpt" or account["planType"] not in PRO:
        raise Failure("requires_chatgpt_pro")
    limits = server.call("account/rateLimits/read", {}, monotonic()+20)["rateLimits"]
    usage = [limits[k]["usedPercent"] for k in ("primary", "secondary") if limits.get(k)]
    if not usage or any(type(v) not in (int, float) or not 0 <= v <= 100 for v in usage):
        raise Failure("unknown_quota")
    row.update(account="chatgpt/"+account["planType"], quota=usage)
    if max(usage) >= 100 or limits.get("rateLimitReachedType"):
        raise Failure("quota_exhausted")


def thread(server):
    opts = dict(model=MODEL, modelProvider="openai", approvalPolicy="never",
                baseInstructions="仅分析合成四人日麻数据，不使用工具。",
                developerInstructions="只输出符合 schema 的 JSON。",
                sandbox="read-only", ephemeral=True, isolatedDynamicTools=True,
                environments=[], dynamicTools=[])
    result = server.call("thread/start", opts, monotonic()+20)
    if (result.get("isolatedDynamicTools") is not True or result["model"] != MODEL
            or result["modelProvider"] != "openai" or result["approvalPolicy"] != "never"
            or not result["thread"]["ephemeral"]
            or result["sandbox"] != {"type": "readOnly", "networkAccess": False}):
        raise Failure("unsafe_thread")
    tid = result["thread"]["id"]
    status = server.call("mcpServerStatus/list", dict(threadId=tid), monotonic()+20)
    if status["nextCursor"] or status["data"]:
        raise Failure("mcp_enabled")
    return tid


def turn(server, tid, req, inputs, schema, row):
    pending = deque()
    params = dict(threadId=tid, input=inputs, outputSchema=schema, effort="low", environments=[])
    start = monotonic()
    deadline = start + 30
    row.update(sent=True, first_ms=None)
    try:
        turn_id = server.call("turn/start", params, deadline, pending)["turn"]["id"]
        final = None
        while True:
            at, msg = pending.popleft() if pending else server.receive(deadline)
            p = msg.get("params", {})
            if p.get("threadId") != tid:
                continue
            method = msg["method"]
            if method == "turn/completed" and p["turn"]["id"] == turn_id:
                if p["turn"]["status"] != "completed":
                    raise Failure(failure_code(p["turn"].get("error")))
                if final is None:
                    raise Failure("missing_answer")
                try:
                    answer = Answer.from_json(final)
                    req.validate_answer(answer)
                except ValueError:
                    raise Failure("invalid_answer") from None
                if monotonic() >= deadline:
                    raise Failure("timeout")
                row.update(action=answer.action_id, chars=len(answer.reason))
                return
            if p.get("turnId") != turn_id:
                continue
            if method == "error":
                raise Failure(failure_code(p.get("error")))
            if method == "model/rerouted":
                raise Failure("rerouted")
            if method == "item/agentMessage/delta" and p["delta"] and row["first_ms"] is None:
                row["first_ms"] = round((at-start)*1000)
            if method in ("item/started", "item/completed"):
                item = p["item"]
                if item["type"] not in ("userMessage", "reasoning", "agentMessage"):
                    raise Failure("unexpected_item")
                if (method == "item/completed" and item["type"] == "agentMessage"
                        and item.get("phase") != "commentary"):
                    final = item["text"]
    finally:
        row["turn_ms"] = ms(start)


def run():
    os.environ["TEMP"] = os.environ["TMP"] = str(Path("scratch").resolve())
    servers = {}
    with LOG.open("x", encoding="utf8") as out, ExitStack() as stack:
        for i, (req, us) in enumerate(requests(30)):
            order = ("image", "json")
            for route in (order if i % 2 == 0 else order[::-1]):
                row = dict(id=req.decision_id, route=route, cold=i == 0, sent=False,
                           ranked=req.akagi.ranked, akagi_us=us)
                inputs, schema = payload(req, route)
                start = monotonic()
                try:
                    if i == 0:
                        servers[route] = connect(stack, row)
                    server = servers[route]
                    tid = thread(server)
                    quota(server, row)
                    row["setup_ms"] = ms(start)
                    turn(server, tid, req, inputs, schema, row)
                    row["status"] = "ok"
                except Failure as error:
                    row["status"] = str(error)
                except (ValueError, KeyError, TypeError, IndexError, AttributeError, OSError):
                    row["status"] = "protocol_or_io"
                row["total_ms"] = ms(start)
                line = json.dumps(row)
                print(line, file=out, flush=True)
                print(line, flush=True)
                if row["status"] != "ok":
                    return 1
            if i == 0:
                print("pair validated", flush=True)
    return 0


if __name__ == "__main__":
    raise SystemExit(run())
