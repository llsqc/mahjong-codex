"""Offline stdio peer. No network, credentials or replay data."""
import json
import sys
import time

case = sys.argv[1]
seen = 0


def emit(**msg):
    print(json.dumps(msg), flush=True)


def event(method, **params):
    emit(method=method, params={"threadId": "T", "turnId": "U", **params})


for raw in sys.stdin.buffer:
    msg = json.loads(raw)
    method = msg["method"]
    if method == "initialized":
        seen = 1
        continue
    seq = msg["id"]
    params = msg["params"]
    result = {}
    if method == "initialize":
        assert params["capabilities"]["experimentalApi"]
        if case == "init":
            emit(id=seq, error={"message": "PRIVATE"})
            continue
        if case == "garbage":
            print("PRIVATE", flush=True)
            continue
    elif method == "account/read":
        assert seen
        account = {"type": "chatgpt", "planType": "prolite", "email": "PRIVATE"}
        if case == "api":
            account = {"type": "apiKey"}
        if case == "logout":
            account = None
        result = {"account": account}
    elif method == "account/rateLimits/read":
        result = {"rateLimits": {"primary": {"usedPercent": 100 if case == "quota" else 8}}}
    elif method == "model/list":
        result = {"data": [{"model": "gpt-6-luna", "hidden": False}]}
    elif method == "config/read":
        result = {"config": {}}
    elif method == "thread/start":
        assert params["environments"] == [] and params["ephemeral"]
        result = dict(isolatedDynamicTools=case != 'unsafe' and params['isolatedDynamicTools'], thread={"id": "T", "ephemeral": True}, model=params["model"],
                      modelProvider=params["modelProvider"], approvalPolicy=params["approvalPolicy"],
                      sandbox={"type": "readOnly", "networkAccess": False})
    elif method == "mcpServerStatus/list":
        result = {"data": [dict(serverInfo=None, tools={"bad": {}} if case == "tools" else {},
                                resources=[], resourceTemplates=[])], "nextCursor": None}
    elif method == "turn/start":
        data = json.loads(params["input"][1]["text"])
        assert set(data) == set("schema_version decision_id mode play_style state actions facts akagi".split())
        assert params["threadId"] == "T" and params["outputSchema"]["additionalProperties"] is False
        if case == "reject":
            emit(id=seq, error={"message": "PRIVATE"})
            continue
        if case == "disconnect":
            break
        if case == "approval":
            emit(id=seq, method="item/commandExecution/requestApproval", params={})
            continue
        if case == "timeout":
            continue
        event("turn/completed", turn={"id": "old", "status": "failed"})
        event("turn/completed", threadId="other", turn={"id": "U", "status": "failed"})
        emit(id=seq-1, error={})
        event("item/agentMessage/delta", delta="{")
        emit(id=seq, result={"turn": {"id": "U"}})
        answer = dict(decision_id=data["decision_id"], action_id="a", fact_ids=["f1"], reason="PRIVATE")
        if case == "stale":
            answer["decision_id"] = "old"
        if case == "failed":
            event("error", willRetry=False, error={"codexErrorInfo": "badRequest", "message": "PRIVATE"})
        event("item/completed", item={"type": "agentMessage", "text": json.dumps(answer)})
        if case == "late":
            time.sleep(.5)
        event("turn/completed", turn={"id": "U", "status": "completed"})
        continue
    else:
        raise RuntimeError
    emit(id=seq, result=result)
