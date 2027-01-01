"""Smoke-test a trusted local build and the synthetic directory produced by CheckPractice."""
from pathlib import Path
import os
import shutil
import subprocess
import sys
import tempfile

if not __debug__:
    raise SystemExit("Assertions required")
package, fixture = (Path(s).resolve(strict=True) for s in sys.argv[1:])
copy = Path(tempfile.mkdtemp(prefix="practice-check-", dir="scratch")).resolve()
shutil.copytree(package, copy, dirs_exist_ok=True)
env = {k: v for k, v in os.environ.items() if not k.upper().startswith("DOTNET_ROOT")}
env["PATH"] = str(Path(os.environ["SystemRoot"]) / "System32")


def run(*args, success=True):
    result = subprocess.run([copy / "MahjongCodex.Practice.exe", *args], cwd=copy, env=env,
                            input="", capture_output=True, encoding="utf8", timeout=20)
    assert result.returncode == (0 if success else 1), result.stderr
    return result.stdout


folder = copy / "practice-journal-v1"
assert "暂无有效" in run("list") and not folder.exists()
for option in ("1", "2", "3", "4", "5"):
    run(option, success=False)
assert not (copy / "akagi.local.json").exists()
shutil.copytree(fixture / folder.name, folder)
before = {p: p.read_bytes() for p in folder.iterdir()}
assert len(before) == 20
items = run("list").splitlines()
assert len(items) == 20 and items[0].startswith("#20 ") and items[-1].startswith("#1 ")
assert sum("四人东风" in item for item in items) == 10
assert sum("四人半庄" in item for item in items) == 10
review = run("diff", "1")
assert "实际 手切 白   Akagi 摸切 1筒   有分歧" in review
assert "普通舍牌匹配" in review and "宝牌指示" in review and "无首显样本" in review
assert sum(run("show", str(i)).count("实际 ") for i in range(1, 21)) == 1654
assert "实=实际舍牌" in review and "荐=建议舍牌" in review
issues = run("issues", "1")
assert "已匹配未记录显示" in issues and "未记录显示" in issues and "有首显且出牌时未过期" in issues
run("issues", "0", success=False)
run("show", "21", success=False)
assert before == {p: p.read_bytes() for p in folder.iterdir()}
assert not (copy / "match-journal-v1").exists()
print("PASS private runtime, offline-only CLI, 20 cold opens, 1654 rows, diff, no writes")

if (fixture / "recovery").is_dir():
    checkpoints = "practice-checkpoints-v1"
    shutil.copytree(fixture / "recovery/hanchan-truncated" / checkpoints, copy / checkpoints)
    shutil.copytree(fixture / "recovery/hanchan-reconnect/practice-rebuilt", copy / "practice-rebuilt")
    [key] = [p.stem for p in (copy / checkpoints).glob("*.mcp")]
    assert key in run("pending")
    assert "未完成检查点" in run("pending", key)
    assert "离线重建 #1" in run("rebuilt")
    assert "离线重建" in run("rebuilt", "1") and "历史恢复 4" in run("rebuilt", "1")
    assert items == run("list").splitlines()
    assert before == {p: p.read_bytes() for p in folder.iterdir()}
    print("PASS separate pending and rebuilt records, no silent import")
