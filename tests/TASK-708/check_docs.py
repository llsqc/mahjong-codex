"""Check only the TASK-708 documentation and its references at a Git revision."""
import hashlib
import json
import posixpath
import re
import struct
import subprocess
import sys
import zlib

rev = sys.argv[1] if len(sys.argv) > 1 else "HEAD"


def git(*args):
    return subprocess.check_output(["git", *args])


def read(name):
    return git("show", rev + ":" + name).decode("utf8")


files = set(git("ls-tree", "-rz", "--name-only", rev).decode("utf8").split("\0"))
paths = json.loads(read("management/orders/TASK-708.json"))["paths"]
assert len(paths) == 8 and set(paths) <= files
docs = {name: read(name) for name in paths if name.endswith(".md")}
links = anchors = 0
images = []
for name, text in docs.items():
    assert not re.search(r"(?i)[a-z]:[\\/]|https?://|[\w.-]+@[\w.-]+|\.worktrees|sk-[A-Za-z0-9_-]{20,}", text), name
    for image, dest in re.findall(r"(!?)\[[^\]]*\]\(([^)]+)\)", text):
        path, _, fragment = dest.partition("#")
        target = posixpath.normpath(posixpath.join(posixpath.dirname(name), path)) if path else name
        assert target in files and not target.startswith("/"), (name, dest)
        links += 1
        if image:
            images.append(target)
        if fragment:
            # These documents only link to simple Chinese headings without punctuation.
            assert re.fullmatch("[一-鿿]+", fragment)
            assert len(re.findall(r"^#+ " + fragment + "$", read(target), re.M)) == 1, dest
            anchors += 1
assert images == ["docs/images/review.png"]
png = git("show", rev + ":" + images[0])
assert hashlib.sha256(png).hexdigest().upper() == "80FD6A7378117F0DBBA29D52118C7185EF5996D485EEE53D90980FD907A4DD56"
assert png[:8] == b"\x89PNG\r\n\x1a\n" and struct.unpack(">II", png[16:24]) == (1960, 1330)
i, chunks = 8, []
while i < len(png):
    n, key = struct.unpack(">I4s", png[i:i + 8])
    chunks.append(key.decode("ascii"))
    assert zlib.crc32(png[i + 4:i + n + 8]) == int.from_bytes(png[i + n + 8:i + n + 12], "big")
    i += 12 + n
assert i == len(png) and chunks == "IHDR sRGB gAMA pHYs IDAT IDAT IDAT IEND".split()
for name, text in docs.items():
    if name.startswith(".github/"):
        assert all(word in text for word in ("凭据", "令牌", "账号", "原始日志", "真实牌谱"))
        if "/ISSUE_TEMPLATE/" in name:
            assert re.match(r'^---\nname: [一-鿿]+\nabout: [一-鿿]+\ntitle: "\[[一-鿿]+\] "\n---\n\n请', text)
        else:
            assert name == ".github/PULL_REQUEST_TEMPLATE.md" and text.count("- [ ] ") == 3
usage = docs["docs/usage.md"]
controls = {
    "dotnet/src/App/Unified/PracticeDesk.cs": "刷新会话|选择日志文件|开始分析|四人东风|四人半庄|仅本地 Akagi|Codex + Akagi",
    "dotnet/src/App/Unified/PracticeLibrary.cs": "麻将知识库|收藏词条|清除条件|返回对局助手",
    "dotnet/src/App/Unified/ClientPages.cs": "记录恢复与明细|保存设置|刷新时查找最近的练习会话",
    "dotnet/src/App/Unified/ReviewPages.cs": "选择日志并重建|未完成的练习记录|离线重建",
    "tools/Practice/PracticeWindow.cs": "确认开始分析|停止本场|inspector.jsonl",
    "tools/Practice/PracticeNavigation.cs": "上一巡|下一巡|上一条|下一条|全部舍牌|仅看分歧|全部局次",
    "tools/Practice/PracticeFrames.cs": "已连接|等待开局",
    "migration/package/Build.md": "build.cmd|MahjongCodex.exe|4 GB|Git for Windows",
    "PRIVACY.md": "订阅额度|仅本地 Akagi|恢复|本人手牌|付费 API",
    "RELEASE.md": "SHA-256|可信摘要|MahjongCodex.exe",
}
count = 0
for path, words in controls.items():
    source = read(path)
    for word in words.split("|"):
        assert word in source and word in usage, (path, word)
        count += 1
print(f"PASS 8 paths, {links} references ({anchors} anchors), 1 PNG ({len(chunks)} chunks), 3 templates, 7 privacy scans, {count} source terms")
