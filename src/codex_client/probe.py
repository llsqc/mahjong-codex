"""TASK-003: one fixed synthetic decision, no arbitrary input or credential handling."""
import argparse
from collections import deque
import json
import os
from pathlib import Path
import queue
import re
import subprocess
import tempfile
import threading
import time

ROOT = Path(__file__).resolve().parents[2]
PRO = ("pro", "prolite")
FIELDS = "schema_version decision_id mode play_style state actions facts akagi".split()


class Failure(Exception):
    pass


def server_command(cli):
    args = [cli, "app-server", "--stdio", "-c", 'model_provider="openai"',
            "-c", 'web_search="disabled"', "-c", "project_doc_max_bytes=0",
            "-c", "mcp_servers={}"]
    for name in ("apps", "plugins", "hooks", "shell_tool", "unified_exec",
                 "multi_agent", "in_app_browser", "shell_snapshot", "browser_use",
                 "browser_use_external", "computer_use"):
        args.extend(["--disable", name])
    return args


class Server:
    def __init__(self, command, cwd):
        env = {k: v for k, v in os.environ.items()
               if not k.upper().startswith(("OPENAI_", "CODEX_API_", "CODEX_ACCESS_"))}
        self.proc = subprocess.Popen(command, cwd=cwd, env=env, stdin=subprocess.PIPE,
                                     stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
        self.seq = 0
        self.messages = queue.Queue()
        self.reader = threading.Thread(target=self._read, daemon=True)
        self.reader.start()

    def _read(self):
        try:
            for line in self.proc.stdout:
                self.messages.put((time.monotonic(), line))
        finally:
            self.messages.put((time.monotonic(), None))

    def close(self):
        if self.proc.poll() is None:
            self.proc.kill()
        self.proc.wait()
        self.reader.join()
        self.proc.stdout.close()
        self.proc.stdin.close()

    def send(self, method, params=None):
        msg = {"method": method}
        if params is not None:
            self.seq += 1
            msg.update(id=self.seq, params=params)
        self.proc.stdin.write(json.dumps(msg, ensure_ascii=False).encode() + b"\n")
        self.proc.stdin.flush()

    def receive(self, deadline):
        remaining = deadline - time.monotonic()
        if remaining <= 0:
            raise Failure("timeout")
        try:
            at, raw = self.messages.get(timeout=remaining)
        except queue.Empty:
            raise Failure("timeout") from None
        if at >= deadline or time.monotonic() >= deadline:
            raise Failure("timeout")
        if raw is None:
            raise Failure("disconnected")
        msg = json.loads(raw)
        if not isinstance(msg, dict):
            raise Failure("invalid")
        if "method" in msg and "id" in msg:
            raise Failure("server_request_denied")
        if msg.get("method") == "account/updated":
            p = msg["params"]
            if p.get("authMode") != "chatgpt" or p.get("planType") not in PRO:
                raise Failure("account_changed")
        return at, msg

    def call(self, method, params, deadline, pending=None):
        self.send(method, params)
        while True:
            at, msg = self.receive(deadline)
            if msg.get("id") == self.seq:
                if "error" in msg:
                    detail = failure_code(msg["error"])
                    raise Failure(detail.replace("turn_failed", "rpc_rejected", 1))
                return msg["result"]
            if pending is not None and "method" in msg:
                pending.append((at, msg))


def model_name(value):
    if not re.fullmatch(r"[a-zA-Z0-9._-]{1,80}", value):
        raise Failure("invalid_model")
    return value


def preflight(server, report):
    def call(method, **params):
        report["stage"] = method
        return server.call(method, params, time.monotonic() + 20)

    call("initialize", clientInfo={"name": "mahjong_probe", "version": "0.1"},
         capabilities={"experimentalApi": True})
    server.send("initialized")
    account = call("account/read", refreshToken=False)["account"]
    if not account:
        raise Failure("not_logged_in")
    if account["type"] == "chatgpt":
        plan = account["planType"]
        report["account"] = "chatgpt/" + (plan if plan in (
            "free", "go", "plus", "pro", "prolite", "team", "business", "enterprise", "edu"
        ) else "unknown")
    if account["type"] != "chatgpt" or account["planType"] not in PRO:
        raise Failure("requires_chatgpt_pro")
    limits = call("account/rateLimits/read")["rateLimits"]
    usage = [limits[k]["usedPercent"] for k in ("primary", "secondary") if limits.get(k)]
    if not usage or any(type(x) not in (float, int) or not 0 <= x <= 100 for x in usage):
        raise Failure("unknown_quota")
    report["used_percent"] = usage
    if max(usage) >= 100 or limits.get("rateLimitReachedType"):
        raise Failure("quota_exhausted")
    models = call("model/list")["data"]
    report["models"] = [model_name(m["model"]) for m in models if not m["hidden"]]
    config = call("config/read")["config"]
    return [k for k, v in (config.get("mcp_servers") or {}).items() if v.get("enabled", True)]


def request():
    fixture = json.loads((ROOT / "contracts/example.json").read_text(encoding="utf-8"))
    data = {k: fixture[k] for k in FIELDS}
    ids = [a["id"] for a in data["actions"]]
    ref = data["akagi"]
    if (data["schema_version"] != 1 or data["mode"] != "deep"
            or ref["decision_id"] != data["decision_id"] or ref["action_id"] not in ids
            or ref["ranked"][0] != ref["action_id"] or sorted(ref["ranked"]) != sorted(ids)):
        raise Failure("invalid_fixture")
    props = {
        "decision_id": {"type": "string", "enum": [data["decision_id"]]},
        "action_id": {"type": "string", "enum": ids},
        "fact_ids": {"type": "array", "items": {"type": "string", "enum": list(data["facts"])}},
        "reason": {"type": "string"},
    }
    return data, {"type": "object", "properties": props, "required": list(props),
                  "additionalProperties": False}


def validate(answer, data):
    if (not isinstance(answer, dict)
            or set(answer) != {"decision_id", "action_id", "fact_ids", "reason"}
            or answer["decision_id"] != data["decision_id"]
            or answer["action_id"] not in [a["id"] for a in data["actions"]]
            or not isinstance(answer["fact_ids"], list)
            or any(k not in data["facts"] for k in answer["fact_ids"])
            or not isinstance(answer["reason"], str)
            or not answer["reason"].strip() or len(answer["reason"]) > 80):
        raise Failure("invalid_answer")


def failure_code(error):
    info = (error or {}).get("codexErrorInfo")
    code = next(iter(info), None) if isinstance(info, dict) else info
    if code in ("usageLimitExceeded", "serverOverloaded", "httpConnectionFailed",
                "responseStreamConnectionFailed", "internalServerError", "unauthorized",
                "badRequest", "sandboxError", "responseStreamDisconnected",
                "responseTooManyFailedAttempts"):
        return code
    message = (error or {}).get("message", "").lower()
    if "isolated" in message and "baseinstructions" in message:
        return "turn_failed_isolation_instructions"
    tags = [k for k in ("unsupported", "not supported", "model", "schema", "invalid",
                        "connection", "network", "environment", "disconnected", "stream",
                        "limit", "quota", "permission", "request", "websocket", "auth",
                        "sandbox", "reasoning", "effort", "account", "400", "401", "403",
                        "429", "502", "503") if k in message]
    return "turn_failed" + "".join("_" + k.replace(" ", "_") for k in tags)


def decide(server, report, timeout):
    data, schema = request()
    report.update(stage="thread/start", decision_id=data["decision_id"])
    model = "gpt-6-luna"
    if model not in report["models"]:
        raise Failure("model_unavailable")
    opts = dict(model=model, modelProvider="openai", approvalPolicy="never",
                baseInstructions="仅分析合成四人日麻数据，不使用工具。", developerInstructions="只输出符合 schema 的 JSON。",
                sandbox="read-only", ephemeral=True, isolatedDynamicTools=True, environments=[], dynamicTools=[])
    instructions = ("仅分析输入的合成四人日麻数据。禁用所有工具。参考同编号 Akagi 排序后独立选择合法动作。"
                    "只返回符合 schema 的 JSON，引用已有事实编号，理由用中文，不超过40字。")
    thread = server.call("thread/start", opts, time.monotonic() + 20)
    tid = thread["thread"]["id"]
    report["model"] = model_name(thread["model"])
    if thread.get("isolatedDynamicTools") is not True:
        raise Failure("isolation_unsupported")
    if (thread["modelProvider"] != "openai" or thread["model"] != model
            or thread["approvalPolicy"] != "never" or not thread["thread"]["ephemeral"]
            or thread["sandbox"] != {"type": "readOnly", "networkAccess": False}):
        raise Failure("unsafe_thread")
    report["stage"] = "mcpServerStatus/list"
    status = server.call(report["stage"], {"threadId": tid}, time.monotonic() + 20)
    report["mcp_entries"] = len(status["data"])
    if status["nextCursor"] or any(
        entry["serverInfo"] or entry["tools"] or entry["resources"] or entry["resourceTemplates"]
        for entry in status["data"]
    ):
        raise Failure("mcp_enabled")
    report.update(stage="turn/start", effort="low", first_ms=None, timeout_s=timeout)
    params = dict(threadId=tid, input=[{"type": "text", "text": instructions},
                                       {"type": "text", "text": json.dumps(data, ensure_ascii=False)}],
                  outputSchema=schema, environments=[], effort="low")
    pending = deque()
    start = time.monotonic()
    deadline = start + timeout
    try:
        turn = server.call("turn/start", params, deadline, pending)["turn"]["id"]
        report["stage"] = "turn/completed"
        final = None
        while True:
            at, msg = pending.popleft() if pending else server.receive(deadline)
            p = msg.get("params", {})
            if p.get("threadId") != tid:
                continue
            method = msg["method"]
            if method == "turn/completed" and p["turn"]["id"] == turn:
                if p["turn"]["status"] != "completed":
                    raise Failure(failure_code(p["turn"].get("error")))
                if final is None:
                    raise Failure("missing_answer")
                answer = json.loads(final)
                validate(answer, data)
                if time.monotonic() >= deadline:
                    raise Failure("timeout")
                report.update(action_id=answer["action_id"], fact_ids=answer["fact_ids"],
                              reason_chars=len(answer["reason"]))
                return
            if p.get("turnId") != turn:
                continue
            if method == "model/rerouted":
                report["model"] = model_name(p["toModel"])
            if method == "error" and not p.get("willRetry"):
                raise Failure(failure_code(p.get("error")))
            if method == "item/agentMessage/delta" and p["delta"] and report["first_ms"] is None:
                report["first_ms"] = round((at - start) * 1000)
            if method in ("item/started", "item/completed"):
                item = p["item"]
                if item["type"] not in ("userMessage", "reasoning", "agentMessage"):
                    raise Failure("unexpected_item")
                if (method == "item/completed" and item["type"] == "agentMessage"
                        and item.get("phase") != "commentary"):
                    final = item["text"]
    finally:
        report["turn_ms"] = round((time.monotonic() - start) * 1000)


def run(command, live=False, timeout=30):
    report = {"stage": "startup"}
    started = time.monotonic()
    try:
        scratch = ROOT / "scratch"
        scratch.mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(dir=scratch) as cwd:
            server = Server(command, cwd)
            try:
                enabled = preflight(server, report)
                if enabled:
                    server.close()
                    safe_command = command.copy()
                    for name in enabled:
                        if not re.fullmatch(r"[a-zA-Z0-9_-]+", name):
                            raise Failure("unsafe_mcp_name")
                        safe_command.extend(["-c", f"mcp_servers.{name}.enabled=false"])
                    server = Server(safe_command, cwd)
                    if preflight(server, report):
                        raise Failure("mcp_enabled")
                report["setup_ms"] = round((time.monotonic() - started) * 1000)
                if live:
                    decide(server, report, timeout)
                report["status"] = "ok"
            finally:
                server.close()
    except Failure as error:
        report["status"] = str(error)
    except (ValueError, TypeError, KeyError, AttributeError, IndexError):
        report["status"] = "invalid"
    except OSError:
        report["status"] = "unavailable"
    report["total_ms"] = round((time.monotonic() - started) * 1000)
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--cli", default="codex.exe" if os.name == "nt" else "codex")
    parser.add_argument("--live", action="store_true")
    parser.add_argument("--timeout", type=int, default=30, choices=range(1, 121), metavar="SECONDS")
    args = parser.parse_args()
    result = run(server_command(args.cli), args.live, args.timeout)
    print(json.dumps(result))
    raise SystemExit(0 if result["status"] == "ok" else 1)
