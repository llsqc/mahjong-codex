import io
import unittest
from unittest.mock import Mock

from check_matrix import FIELDS, MATRIX, parse, validate
from src.settings import Settings, SettingsError, load


class MatrixTests(unittest.TestCase):
    def setUp(self):
        self.lines = MATRIX.read_text(encoding="utf-8").splitlines()
        self.rows = list(parse(self.lines))
        self.index = {row["event"]: row for row in self.rows}

    def test_complete_repeatable_and_order_independent(self):
        original = list(parse(self.lines))
        for rows in (self.rows, self.rows, reversed(self.rows)):
            self.assertEqual(validate(rows), 22)
        self.assertEqual(original, self.rows)

    def test_missing_fields(self):
        for field in sorted(FIELDS):
            with self.subTest(field=field), self.assertRaisesRegex(ValueError, "fields"):
                validate([{k: v for k, v in self.rows[0].items() if k != field}, *self.rows[1:]])

    def test_bad_documents(self):
        for line in ('{"a":1,"a":2}', '{', ''):
            with self.subTest(line=line), self.assertRaisesRegex(ValueError, "line 1"):
                list(parse([line]))
        for row in (None, [], dict(self.rows[0], extra=True)):
            with self.assertRaisesRegex(ValueError, "fields"):
                validate([row])

    def test_minimum_and_required_coverage(self):
        for size, error in ((0, "too few"), (15, "too few"), (16, "missing events"),
                            (21, "missing events")):
            with self.subTest(size=size), self.assertRaisesRegex(ValueError, error):
                validate(self.rows[:size])
        with self.assertRaisesRegex(ValueError, "duplicate event"):
            validate(self.rows + self.rows[:1])

    def test_invalid_values_and_conflicts(self):
        for event, field, value in (
            ("first_launch", "event", []),
            ("first_launch", "event", "unknown"),
            ("truncated", "recover", ["restore_backup", "overwrite"]),
            ("future_version", "recover", ["downgrade"]),
            ("logs_moved", "recover", ["select_worker"]),
            ("worker_moved", "forbid", ["change_logs", "change_logs"]),
            ("disconnected", "result", "retain"),
            ("idle_before_deadline", "result", "reset"),
            ("quota_unknown", "notice", "额度未知，继续请求。"),
            ("quota_empty", "forbid", ["paid_api", "retry"]),
            ("quota_empty_stale_ref", "result", "reference_only"),
            ("local_model_missing_no_ref", "result", "reference_only"),
            ("cloud_model_missing", "recover", ["switch_model"]),
            ("one_candidate", "recover", "select_session"),
            ("one_candidate", "forbid", [{}]),
            ("stale_candidate", "unverified", []),
            ("duplicate", "notice", "  "),
            ("duplicate", "notice", None),
        ):
            row = self.index[event]
            with self.subTest(event=event, field=field), self.assertRaisesRegex(ValueError, field):
                validate([dict(r, **{field: value}) if r is row else r for r in self.rows])

    def test_config_results_in_memory(self):
        inputs = {
            "first_launch": None,
            "v1_minimal": b'{"schema_version":1}',
            "reserved_preferences": b'{"schema_version":1,"decision_mode":"fast","play_style":"safe"}',
            "legacy_unversioned": b'{"timeout_ms":3000}',
            "future_version": b'{"schema_version":2}',
            "truncated": b'{"schema_version":',
            "duplicate": b'{"schema_version":1,"schema_version":1}',
            "timeout_over": b'{"schema_version":1,"timeout_ms":5001}',
            "logs_in_v1": b'{"schema_version":1,"logs_dir":"synthetic"}',
        }
        for event, data in inputs.items():
            with self.subTest(event=event):
                path = Mock(spec=["open"])
                if data is None:
                    path.open.side_effect = FileNotFoundError
                else:
                    path.open.return_value = io.BytesIO(data)
                try:
                    settings = load(path)
                except SettingsError as error:
                    actual = str(error)
                else:
                    self.assertEqual(settings.effective(), Settings())
                    if event == "reserved_preferences":
                        self.assertEqual((settings.decision_mode, settings.play_style), ("fast", "safe"))
                    actual = "defaults" if settings == Settings() else "effective"
                path.open.assert_called_once_with("rb")
                self.assertEqual(actual, self.index[event]["result"])

    def test_budget_edges(self):
        for ms in (1, 5000):
            self.assertEqual(Settings(timeout_ms=ms).effective().timeout_ms, ms)
        for ms in (True, 0, 5001):
            with self.assertRaisesRegex(SettingsError, "invalid_timeout"):
                Settings(timeout_ms=ms)

    def test_idle_display_boundary(self):
        for elapsed, event in ((4999, "idle_before_deadline"), (5000, "idle_at_deadline")):
            self.assertEqual(self.index[event]["result"], "retain" if elapsed < 5000 else "clear")
