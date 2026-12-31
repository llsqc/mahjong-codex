"""Offline acceptance data checks. No service, path discovery or UI calls."""
import json
from pathlib import Path

MATRIX = Path(__file__).with_name("matrix.ndjson")
FIELDS = {"event", "result", "notice", "recover", "forbid", "unverified"}
MIN_CASES = 16

# Expected result, allowed recovery choices, required bans, evidence gap,
# and fixed acceptance copy for this snapshot.
RULES = {
    "first_launch": ("defaults", "configure continue", "auto_save", "desktop",
        "首次启动，使用默认设置。"),
    "v1_minimal": ("defaults", "continue", "auto_save", "desktop",
        "已补齐默认设置。"),
    "reserved_preferences": ("effective", "review_settings", "auto_save run_reserved", "desktop",
        "预留选项尚未开放，本次使用深度模式和均衡风格。"),
    "legacy_unversioned": ("invalid_document", "manual_migration restore_backup", "overwrite guess_version", "migration_ui",
        "缺少配置版本，请保留原件并手动迁移。"),
    "future_version": ("unsupported_version", "compatible_version", "overwrite downgrade", "migration_ui",
        "配置版本过新，请使用兼容版本。"),
    "truncated": ("invalid_json", "restore_backup", "overwrite", "disk_recovery",
        "配置内容损坏，请从备份恢复。"),
    "duplicate": ("duplicate_key", "repair_copy", "overwrite last_wins", "disk_recovery",
        "配置字段重复，请检查原件。"),
    "timeout_over": ("invalid_timeout", "edit_timeout", "overwrite extend_deadline", "desktop",
        "超时预算超出范围，请设置为 1 至 5000 毫秒。"),
    "logs_in_v1": ("unknown_key", "separate_logs", "overwrite reuse_worker", "path_ui",
        "网页目录须单独指定，当前配置不支持此字段。"),
    "worker_moved": ("local_off", "select_worker", "change_logs scan_disk", "worker",
        "本地引擎路径已失效，请重新选择程序。"),
    "logs_moved": ("reset", "select_logs", "change_worker keep_action auto_select", "live_logs",
        "网页目录已变更，请重新选择会话并等待可信开局。"),
    "worker_as_logs": ("reject_root", "select_logs", "change_worker infer_parent", "path_ui",
        "引擎文件不能作为网页目录，请单独选择 logs。"),
    "one_candidate": ("select", "select_session", "auto_select", "live_logs",
        "找到一个会话，请确认选择。"),
    "stale_candidate": ("rescan", "rescan", "auto_select reuse_candidate", "live_logs",
        "所选会话已变更，请重新扫描。"),
    "disconnected": ("reset", "select_session", "keep_action auto_select reuse_flow", "live_logs",
        "网页会话已断连，已清空建议，请重选并等待可信开局。"),
    "idle_before_deadline": ("retain", "wait", "false_disconnect extend_deadline", "live_logs",
        "等待新事件，当前建议仅在有效期内可见。"),
    "quota_empty": ("reference_only", "manual_play", "send paid_api retry", "real_service",
        "额度已耗尽，仅显示本轮有效的 Akagi 参考。"),
    "quota_unknown": ("reference_only", "manual_play", "send paid_api retry", "real_service",
        "额度未知，仅显示本轮有效的 Akagi 参考。"),
    "cloud_model_missing": ("reference_only", "manual_play", "send paid_api switch_model", "real_service",
        "云端模型不可用，仅显示本轮有效的 Akagi 参考。"),
    "local_model_missing_no_ref": ("no_action", "check_model manual_play", "send cached_ref keep_action", "worker",
        "本地模型缺失且无本轮参考，请自行操作。"),
    "quota_empty_stale_ref": ("no_action", "manual_play", "send paid_api cached_ref keep_action", "real_service",
        "额度已耗尽且参考编号不符，请自行操作。"),
    "idle_at_deadline": ("clear", "manual_play", "keep_action false_disconnect extend_deadline", "live_logs",
        "建议已到期，请自行操作。"),
}


def unique_object(pairs):
    obj = dict(pairs)
    if len(obj) != len(pairs):
        raise ValueError("duplicate key")
    return obj


def parse(lines):
    for number, line in enumerate(lines, 1):
        try:
            yield json.loads(line, object_pairs_hook=unique_object)
        except (ValueError, RecursionError):
            raise ValueError(f"line {number}: invalid JSON or duplicate key") from None


def validate(rows):
    seen = set()
    for number, row in enumerate(rows, 1):
        if not isinstance(row, dict) or row.keys() != FIELDS:
            raise ValueError(f"row {number}: fields")
        event = row["event"]
        if not isinstance(event, str) or event not in RULES or event in seen:
            raise ValueError(f"row {number}: unknown or duplicate event")
        seen.add(event)
        result, choices, bans, gap, phrase = RULES[event]
        if row["result"] != result:
            raise ValueError(f"{event}: result")
        if row["notice"] != phrase:
            raise ValueError(f"{event}: notice")
        for field, expected in (("recover", choices), ("forbid", bans), ("unverified", gap)):
            values = row[field]
            if (not isinstance(values, list) or not all(isinstance(v, str) for v in values)
                    or sorted(values) != sorted(expected.split())):
                raise ValueError(f"{event}: {field}")
    if len(seen) < MIN_CASES:
        raise ValueError("too few cases")
    missing = RULES.keys() - seen
    if missing:
        raise ValueError("missing events: " + ", ".join(sorted(missing)))
    return len(seen)


if __name__ == "__main__":
    with MATRIX.open(encoding="utf-8") as stream:
        print(f"OK {validate(parse(stream))} cases")
