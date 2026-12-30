"""Summarize a sanitized campaign, keeping failed attempts in denominators."""
import json
from math import ceil
from pathlib import Path
import sys


def percentiles(values):
    values = sorted(values)
    if not values:
        return None
    return [values[ceil(len(values)*q/100)-1] for q in (50, 95)]


def summary(rows):
    pairs = {}
    for row in rows:
        pair = pairs.setdefault(row["id"], {})
        if row["route"] not in ("json", "image") or row["route"] in pair:
            raise ValueError("unexpected or repeated route")
        pair[row["route"]] = row
        if len(pair) == 2 and pair["image"]["ranked"] != pair["json"]["ranked"]:
            raise ValueError("reference mismatch")

    result = {}
    for route in ("image", "json"):
        for group, cold in (("all", None), ("cold", True), ("warm", False)):
            sample = [r for r in rows if r["route"] == route and
                      (cold is None or cold == r["cold"])]
            valid = [r for r in sample if r["status"] == "ok"]
            result[route+"_"+group] = dict(
                attempts=len(sample), sent=sum(r["sent"] for r in sample),
                valid=len(valid), failed=len(sample)-len(valid),
                invalid=sum(r["status"] == "invalid_answer" for r in sample),
                timeout=sum(r["status"] == "timeout" for r in sample),
                within_5s=sum(r["total_ms"] <= 5000 for r in valid),
                turn_5s=sum(r["turn_ms"] <= 5000 for r in valid),
                **{key: percentiles(r[key] for r in valid if r[key] is not None)
                   for key in ("setup_ms", "first_ms", "turn_ms", "total_ms")})
    complete = [(p["image"], p["json"]) for p in pairs.values()
                if len(p) == 2 and all(r["status"] == "ok" for r in p.values())]
    result["pairs"] = dict(valid=len(complete), same=sum(a["action"] == b["action"]
                                                          for a, b in complete),
                           akagi_us=percentiles(a["akagi_us"] for a, _ in complete),
                           image_minus_json_ms=percentiles(a["total_ms"] - b["total_ms"]
                                                           for a, b in complete))
    return result


if __name__ == "__main__":
    print(json.dumps(summary([json.loads(line) for line in
                              Path(sys.argv[1]).read_text(encoding="utf8").splitlines()]),
                     indent=2))
