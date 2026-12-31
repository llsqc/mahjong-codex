"""Explicit, local preview settings. Use settings.effective() for runtime values."""

import json
import os
import tempfile
from dataclasses import asdict, dataclass, field, fields, replace
from pathlib import Path, PureWindowsPath

_MAX_BYTES = 256 * 1024


class SettingsError(ValueError):
    """A fixed reason code safe for display without input values or paths."""


@dataclass(frozen=True, slots=True)
class Settings:
    schema_version: int = 1
    akagi_path: str | None = field(default=None, repr=False)
    decision_mode: str = "deep"
    timeout_ms: int = 5000
    play_style: str = "balanced"

    def __post_init__(self):
        if type(self.schema_version) is not int or self.schema_version != 1:
            raise SettingsError("unsupported_version")
        if type(self.timeout_ms) is not int or not 1 <= self.timeout_ms <= 5000:
            raise SettingsError("invalid_timeout")
        if type(self.decision_mode) is not str or self.decision_mode not in ("deep", "smart", "fast"):
            raise SettingsError("invalid_mode")
        if type(self.play_style) is not str:
            raise SettingsError("invalid_style")
        if self.play_style not in ("balanced", "safe", "high_value"):
            object.__setattr__(self, "play_style", "balanced")
        if self.akagi_path is not None:
            _validate_path(self.akagi_path)

    def effective(self) -> "Settings":
        """Keep reserved preferences on disk only."""
        return replace(self, decision_mode="deep", play_style="balanced")


def _validate_path(value: str) -> None:
    # Check syntax only. Never resolve the worker, probe a share or start a service.
    if type(value) is not str or not value.strip() or len(value) > 32767:
        raise SettingsError("invalid_path")
    path = PureWindowsPath(value)
    if (not path.name or path.name == ".." or value.endswith(("/", "\\"))
            or path.drive.startswith("\\") or (path.drive and not path.root)
            or any(c in '<>:"|?*' or ord(c) < 32 or 0xD800 <= ord(c) <= 0xDFFF
                   for c in value[len(path.drive):])):
        raise SettingsError("invalid_path")


def _unique_object(pairs):
    result = dict(pairs)
    if len(result) != len(pairs):
        raise SettingsError("duplicate_key")
    return result


def load(path: Path) -> Settings:
    """Missing files have defaults. Invalid files are never silently overwritten."""
    try:
        with path.open("rb") as stream:
            data = stream.read(_MAX_BYTES + 1)
    except FileNotFoundError:
        return Settings()
    except (OSError, ValueError):
        raise SettingsError("read_failed") from None
    if len(data) > _MAX_BYTES:
        raise SettingsError("too_large")
    try:
        values = json.loads(data.decode("utf-8"), object_pairs_hook=_unique_object)
    except SettingsError:
        raise
    except (ValueError, RecursionError):
        raise SettingsError("invalid_json") from None
    if not isinstance(values, dict) or "schema_version" not in values:
        raise SettingsError("invalid_document")
    if values.keys() - {item.name for item in fields(Settings)}:
        raise SettingsError("unknown_key")
    return Settings(**values)


def save(path: Path, settings: Settings) -> None:
    """Replace the destination after flushing a validated sibling file."""
    if type(settings) is not Settings:
        raise SettingsError("invalid_settings")
    values = asdict(replace(settings))
    data = (json.dumps(values, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    temporary = None
    try:
        path.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as stream:
            temporary = stream.name
            stream.write(data)
            stream.flush()
            os.fsync(stream.fileno())
        os.replace(temporary, path)
        temporary = None
    except (OSError, ValueError):
        raise SettingsError("write_failed") from None
    finally:
        if temporary is not None:
            try:
                os.unlink(temporary)
            except OSError:
                pass
