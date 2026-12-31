"""One synthetic turn on inherited pipes, no service setup or network."""
import json
import os
import sys


def emit(**message):
    print(json.dumps(message), flush=True)


def main(mode):
    msg = json.loads(sys.stdin.buffer.readline())
    assert msg["method"] == "turn/start"
    params = msg["params"]
    req = json.loads(params["input"][0]["text"])
    assert req["decision_id"] == req["akagi"]["decision_id"]
    emit(id=msg["id"], result={"turn": {"id": "t"}})
    if mode == "exit":
        sys.exit(23)
    if mode in ("disconnect", "hang"):
        if mode == "disconnect":
            os.close(1)
        sys.stdin.buffer.readline()  # owner must release the blocked worker
        return
    key = req["actions"][-1]["id"]
    answer = dict(decision_id=req["decision_id"], action_id=key, fact_ids=[], reason="ok")
    if mode == "stale":
        answer["decision_id"] = "old/hand/1"
    if mode == "unknown":
        answer["action_id"] = "unknown"
    text = "{" if mode == "malformed" else json.dumps(answer)
    emit(method="item/completed", params=dict(threadId=params["threadId"], turnId="t",
         item=dict(type="agentMessage", text=text)))
    emit(method="turn/completed", params=dict(threadId=params["threadId"],
         turn=dict(id="t", status="completed")))


if __name__ == "__main__":
    main(sys.argv[1])
