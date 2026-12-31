"""Synthetic stdio service. No credentials, model or network."""
import json
from pathlib import Path
import sys
import time

case, trace = sys.argv[1:3]
count = reads = 0


def emit(**data):
    print(json.dumps(data), flush=True)


def event(method, **params):
    emit(method=method, params={"threadId": tid, "turnId": "U", **params})


for line in sys.stdin.buffer:
    msg = json.loads(line)
    method = msg["method"]
    with Path(trace).open("a", encoding="ascii") as f:
        print(method, file=f)
    if method == "initialized":
        continue
    p = msg["params"]
    seq = msg["id"]
    result = {}
    if method == "initialize":
        assert p["capabilities"]["experimentalApi"]
        if case == "bad_json":
            print("PRIVATE", flush=True)
            continue
        if case == "init":
            emit(id=seq, error={"message": "PRIVATE"})
            continue
    elif method == "config/read":
        blocked = "mcp_servers.fixture.enabled=false" in sys.argv
        enabled = case == "persistent" or (case == "mcp" and not blocked)
        result = {"config": {"mcp_servers": {"fixture": {"enabled": enabled}}}}
    elif method == "account/read":
        reads += 1
        assert p == {"refreshToken": False}
        account = dict(type="chatgpt", planType="prolite", email="PRIVATE")
        if case == "api" and reads > 1:
            account = dict(type="apiKey")
        result = dict(account=account)
    elif method == "account/rateLimits/read":
        usage = 100 if case == "quota" and reads > 1 else 7
        result = dict(rateLimits=dict(primary=dict(usedPercent=3), secondary=dict(usedPercent=usage)))
        if case == "unknown":
            result = dict(rateLimits={})
    elif method == "model/list":
        result = dict(data=[dict(model="gpt-6-luna", hidden=case == "hidden")])
    elif method == "thread/unsubscribe":
        assert p == {"threadId": tid}
        event("item/completed", item=dict(type="agentMessage", text="PRIVATE"))
        event("turn/completed", turn=dict(id="U", status="failed"))
        result = dict(status="unsubscribed")
    elif method == "thread/start":
        count += 1
        tid = "T1" if case == "reuse" else f"T{count}"
        assert p["ephemeral"] and p["isolatedDynamicTools"] and not p["allowProviderModelFallback"]
        assert p["environments"] == p["dynamicTools"] == []
        assert p["sandbox"] == "read-only" and p["approvalPolicy"] == "never"
        result = dict(thread=dict(id=tid, ephemeral=True, turns=[]), model=p["model"],
                      isolatedDynamicTools=case != "unsafe", modelProvider=p["modelProvider"],
                      approvalPolicy=p["approvalPolicy"], sandbox=dict(type="readOnly", networkAccess=False))
    elif method == "mcpServerStatus/list":
        assert p["threadId"] == tid
        result = dict(data=[{}] if case == "tools" else [], nextCursor=None)
    elif method == "turn/start":
        assert p["threadId"] == tid and p["environments"] == [] and len(p["input"]) == 1
        data = json.loads(p["input"][0]["text"])
        assert set(data) == set("schema_version decision_id mode play_style state actions facts akagi".split())
        did = data["decision_id"]
        schema = p["outputSchema"]
        assert not schema["additionalProperties"]
        assert schema["properties"]["decision_id"]["enum"] == [did]
        ids = [a["id"] for a in data["actions"]]
        assert schema["properties"]["action_id"]["enum"] == ids
        if not data["facts"]:
            assert schema["properties"]["fact_ids"]["maxItems"] == 0
        if case == "disconnect":
            break
        if case == "approval":
            emit(id=seq, method="item/commandExecution/requestApproval", params={})
            continue
        if case == "reject":
            emit(id=seq, error=dict(message="PRIVATE"))
            continue
        event("turn/completed", turn=dict(id="old", status="failed"))
        event("turn/completed", threadId="other", turn=dict(id="U", status="failed"))
        emit(id=seq-1, error={})
        event("item/agentMessage/delta", delta="{")
        emit(id=seq, result=dict(turn=dict(id="U")))
        if case == "changed":
            event("account/updated", authMode="apiKey")
        if case == "limit":
            event("account/rateLimits/updated", rateLimits=dict(primary=dict(usedPercent=100)))
        if case == "tool":
            event("item/started", item=dict(type="commandExecution"))
        if case == "reroute":
            event("model/rerouted", toModel="other")
        answer = dict(decision_id=did, action_id=ids[-1], fact_ids=list(data["facts"]), reason="合成")
        if case == "stale":
            answer["decision_id"] = "other/h/1"
        if case == "action":
            answer["action_id"] = "unknown"
        if case == "fact":
            answer["fact_ids"] = ["unknown"]
        text = "PRIVATE" if case == "refusal" else json.dumps(answer)
        event("item/completed", item=dict(type="agentMessage", text=text, phase="commentary"))
        if case != "missing":
            event("item/completed", item=dict(type="agentMessage", text=text))
        if case == "double":
            event("item/completed", item=dict(type="agentMessage", text=text))
        if case == "late":
            time.sleep(2)
        event("turn/completed", turn=dict(id="U", status="failed" if case == "failed" else "completed"))
        continue
    else:
        raise AssertionError
    emit(id=seq, result=result)
    if case == "blocked" and method == "mcpServerStatus/list":
        time.sleep(3)
