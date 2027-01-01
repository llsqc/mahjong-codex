"""Run on a trusted local Batch23D package and a TASK-700 candidate scratch directory."""
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile


def check(package, fixture):
    target = Path(tempfile.mkdtemp(prefix="history-", dir="scratch")).resolve()
    print("history test", target.name, flush=True)
    shutil.copytree(package, target, dirs_exist_ok=True)
    journal = target / "match-journal-v1"
    shutil.copytree(fixture / "match-journal-v1", journal)
    original = {p: p.read_bytes() for p in journal.iterdir()}
    assert len(original) == 20
    for i in range(1, 21):
        assert json.loads(original[journal / f"{i:016}.json"])["MatchId"] == f"demo-{i:02}"
    exe = target / "MahjongCodex.History.exe"
    env = {k: v for k, v in os.environ.items() if not k.upper().startswith("DOTNET_ROOT")}
    env["PATH"] = str(Path(os.environ["SystemRoot"]) / "System32")
    commands = ["list east", "list south"] + [f"show {i}" for i in range(1, 21)]
    commands += ["show 6 1 1", "diff 6", "export 6", "import 6", "list", "q"]
    result = subprocess.run([exe], input="\n".join(commands) + "\n", cwd=target, env=env,
                            capture_output=True, encoding="utf8", timeout=120, check=True)
    assert not result.stderr, result.stderr
    sections = result.stdout.split("复盘 > ")
    assert len(sections) == len(commands) + 1
    assert [len(re.findall(r"#\d+  ", x)) for x in sections[:3]] == [20, 10, 10]
    summaries = [re.search(r"共 (\d+) 巡，动作不同 (\d+) 巡，证据不足 (\d+) 巡", s)
                 for s in sections[3:23]]
    assert all(summaries)
    total, different, missing = [sum(int(s[i]) for s in summaries) for i in (1, 2, 3)]
    assert total == 1498 and 0 < different <= total - missing
    assert "局 1" in sections[23] and "共 1 巡" in sections[23]
    assert sections[24].count("|  实际") == int(summaries[5][2])
    assert "已校验 21 场" in sections[27]
    assert all(p.read_bytes() == content for p, content in original.items())
    assert json.loads((journal / f"{21:016}.json").read_bytes())["MatchId"] == "demo-06"
    print(f"PASS history 20 games, {total} turns, {different} different, {missing} insufficient")


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Assertions required")
    check(*(Path(arg).resolve(strict=True) for arg in sys.argv[1:]))
