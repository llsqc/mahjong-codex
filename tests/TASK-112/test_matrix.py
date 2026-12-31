import itertools
import unittest
from unittest.mock import patch

import check_matrix as matrix


class CompatibilityTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows = matrix.FIXTURE.read_text(encoding="utf-8").splitlines()[1:]

    def test_fixture_and_order(self):
        for rows in (self.rows, reversed(self.rows)):
            self.assertEqual(matrix.validate("\n".join(rows)), 32)

    def test_header_and_free_text(self):
        data = matrix.FIXTURE.read_text(encoding="utf-8")
        self.assertEqual(matrix.validate(data), 32)
        with self.assertRaises(ValueError):
            matrix.validate(data + "\n# arbitrary metadata")

    def test_required_and_unique(self):
        for i, row in enumerate(self.rows):
            for rows in (self.rows[:i] + self.rows[i+1:], self.rows + [row]):
                with self.assertRaises(ValueError):
                    matrix.validate("\n".join(rows))

    def test_reject_unsafe_or_malformed_expectations(self):
        for row in self.rows:
            fields = row.split()
            for i in range(4, len(fields)):
                changed = fields.copy()
                changed[i] = "auto_start"
                with self.assertRaises(ValueError):
                    matrix.validate("\n".join([" ".join(changed), *[r for r in self.rows if r != row]]))
        for bad in (self.rows[0] + " extra", " ".join(self.rows[0].split()[:-1])):
            with self.assertRaises(ValueError):
                matrix.validate("\n".join([bad, *self.rows[1:]]))

    def test_metadata_allowlist_and_redaction(self):
        for i in range(4):
            for bad in (None, False, 1, [], {}, "X:/fiction", "synthetic-token", ""):
                args = self.rows[0].split()[:4]
                args[i] = bad
                with self.assertRaisesRegex(ValueError, "^invalid synthetic metadata$"):
                    matrix.evaluate(*args)
        with self.assertRaisesRegex(ValueError, "^line 1: invalid metadata$"):
            matrix.validate("synthetic-token local_x64 unknown missing")

    def test_all_combinations_are_independent_and_offline(self):
        with patch("builtins.open", side_effect=AssertionError), \
             patch("os.scandir", side_effect=AssertionError), \
             patch("subprocess.Popen", side_effect=AssertionError), \
             patch("socket.socket", side_effect=AssertionError):
            for log, worker, protocol, weights in itertools.product(*matrix.AXES):
                result = matrix.evaluate(log, worker, protocol, weights)
                baseline = matrix.evaluate(log, "local_x64", "resident066", "four_match")
                self.assertEqual(result[:2], baseline[:2])
                self.assertEqual(result[2:], matrix.evaluate(
                    "selected", worker, protocol, weights)[2:])
                good = worker == "local_x64" and protocol == "resident066" and weights == "four_match"
                self.assertEqual(result[-2:], ("eligible" if good else "blocked", "web_off"))

    def test_selection_and_rotation(self):
        for observation, expected in (
            ("single", ("select", "choose")),
            ("multiple", ("select", "choose")),
            ("idle_poll", ("connected", "keep")),
            ("replaced_before_open", ("stale", "rescan")),
            ("rotated", ("disconnected", "reset_once")),
            ("truncated", ("disconnected", "reset_once")),
            ("lost_read", ("disconnected", "reset_once")),
        ):
            self.assertEqual(matrix.evaluate(observation, "missing", "unknown", "missing")[:2], expected)
