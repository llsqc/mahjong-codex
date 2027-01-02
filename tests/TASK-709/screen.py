"""Read fixed public-candidate Git objects only. Report counts, never matching lines."""
from collections import Counter
import re
from subprocess import check_output

base = "6cbdde79266bfc2eea95649c1cacfcd26b6d0ab8"
rev = "553544ef3a9d1cf105965696f650abd366ad02bf"


def git(*args, **kwargs):
    return check_output(["git", *args], **kwargs)


def tree(commit):
    result = {}
    for row in git("ls-tree", "-rz", commit).split(b"\0"):
        if not row:
            continue
        meta, name = row.split(b"\t", 1)
        mode, kind, oid = meta.split()
        assert mode in (b"100644", b"100755") and kind == b"blob"
        result[name.decode()] = oid
    return result


deny = re.compile(r"(?i)(?:^|/)(?:\.env(?:\..*)?|\.build-cache|scratch|dist|bin|obj|inspector\.jsonl|auth\.json|session-bindings\.json|credentials|cookies|practice-journal-v1|akagi\.local\.json)(?:$|/)|\.(?:exe|dll|log|pdb|pfx|pem|key|p12|zip|7z|nupkg|safetensors|pt|onnx|bin|sqlite)$")
patterns = {
    "private-key": rb"-----BEGIN (?:[A-Z]+ )?PRIVATE KEY-----",
    "key-like": rb"\b(?:sk-[\w-]{20,}|gh[pousr]_[\w]{30,}|github_pat_[\w]{25,}|AKIA[0-9A-Z]{16})",
    "bearer": rb"(?i)\bbearer\s+[a-z0-9_.=-]{20,}",
    "assignment": rb'(?i)(?:password|access_token|refresh_token|api_key|client_secret)["\x27]?\s*[:=]\s*["\x27][a-z0-9._/+=-]{12,}',
    "url-auth": rb"(?i)https?://[^/\s:@]+:[^/\s@]+@",
    "profile-path": rb"(?i)(?:[A-Z]:[\\/]+Users[\\/]+|/(?:home|Users)/)[^/\\\s]+",
    "mail-like": rb"(?i)\b[\w.+-]+@[\w.-]+\.[a-z]{2,}\b",
    "local-drive": rb"(?i)\b[A-Z]:[\\/]",
    "session-id": rb"\b[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}\b",
}
patterns = {k: re.compile(v) for k, v in patterns.items()}
current = tree(rev)
previous = tree(base)
delta = {p: oid for p, oid in current.items() if previous.get(p) != oid}
history = {}
commits = git("rev-list", base + ".." + rev).decode().splitlines()
for commit in commits:
    for name, oid in tree(commit).items():
        if previous.get(name) != oid:
            history[name, oid] = oid

for label, entries in [("tree", current), ("delta", delta), ("history", history)]:
    by_name = [(key[0] if isinstance(key, tuple) else key, oid) for key, oid in entries.items()]
    selected = [(name, oid) for name, oid in by_name if not deny.search(name)]
    counts = Counter()
    data = git("cat-file", "--batch", input=b"".join(oid + b"\n" for _, oid in selected))
    i = 0
    for name, oid in selected:
        end = data.index(b"\n", i)
        actual, kind, size = data[i:end].split()
        assert actual == oid and kind == b"blob"
        i = end + 1
        blob = data[i:i + int(size)]
        i += int(size) + 1
        if b"\0" in blob:
            counts["binary"] += 1
            continue
        for tag, pattern in patterns.items():
            if pattern.search(blob):
                counts[tag] += 1
                if tag == "mail-like":
                    if b"git@github.com:" in blob:
                        counts["SSH"] += 1
                    elif all(b"example." in m or m.endswith(b".invalid") for m in pattern.findall(blob)):
                        counts["example"] += 1
    assert i == len(data)
    print(label, len(entries), "excluded/suspicious", len(entries)-len(selected), dict(counts))

addresses = set(git("log", "--format=%ae%n%ce", base + ".." + rev).splitlines())
review = [a for a in addresses if b"noreply" not in a and not a.endswith((b".invalid", b".local"))]
print("commits", len(commits), "non-placeholder addresses to confirm", len(review))
