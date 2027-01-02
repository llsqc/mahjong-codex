"""Local, immutable v1 values. No implicit conversion of JSON scalar types."""
import json
import math
import re
from dataclasses import dataclass, field
from types import MappingProxyType


def check(condition, code):
    if not condition:
        raise ValueError(code)


def integer(x, low=None, high=None):
    check(type(x) is int and (low is None or x >= low)
          and (high is None or x <= high), "integer")
    return x


def seat(x):
    return integer(x, 0, 3)


def probability(x):
    check(type(x) in (int, float) and 0 <= x <= 1, "probability")


def label(x):
    check(type(x) is str and x.strip(), "text")
    x.encode("utf8")
    return x


def fields(data, required, optional=""):
    check(type(data) is dict and set(required.split()) <= data.keys()
          <= set(required.split() + optional.split()), "fields")


def array(x, size=None):
    check(type(x) is list and (size is None or len(x) == size), "array")
    return x


def freeze(x):
    if isinstance(x, Tile):
        return str(x)
    if isinstance(x, Record):
        return x
    if type(x) is dict:
        return MappingProxyType({label(k): freeze(v) for k, v in x.items()})
    if type(x) is list:
        return tuple(map(freeze, x))
    check(x is None or type(x) in (int, bool, str)
          or (type(x) is float and math.isfinite(x)), "json")
    if type(x) is str:
        x.encode("utf8")
    return x


def plain(x):
    if isinstance(x, Record):
        return x.to_dict()
    if isinstance(x, MappingProxyType):
        return {k: plain(v) for k, v in x.items()}
    if isinstance(x, tuple):
        return list(map(plain, x))
    return x


def invalid_number(_):
    raise ValueError("nonfinite")


def unique(pairs):
    data = dict(pairs)
    check(len(data) == len(pairs), "duplicate_key")
    return data


class Record:
    __slots__ = ("_data",)

    def __new__(cls, data):
        check(type(data) is dict, "object")
        values = data.copy()
        cls.validate(values)
        obj = super().__new__(cls)
        object.__setattr__(obj, "_data", freeze(values))
        return obj

    def __setattr__(self, name, value):
        raise AttributeError("immutable")

    def __delattr__(self, name):
        raise AttributeError("immutable")

    def __getattr__(self, key):
        if key in self._data:
            return self._data[key]
        raise AttributeError(key)

    def __eq__(self, other):
        return type(other) is type(self) and self._data == other._data

    def to_dict(self):
        return plain(self._data)

    def to_json(self):
        return json.dumps(self.to_dict(), ensure_ascii=False, allow_nan=False, sort_keys=True)

    @classmethod
    def from_json(cls, raw):
        check(isinstance(raw, (str, bytes)), "json")
        return cls(json.loads(raw, object_pairs_hook=unique, parse_constant=invalid_number))


class Tile(str):
    def __new__(cls, code):
        check(isinstance(code, str) and re.fullmatch(r"[0-9][mps]|[1-7]z", code), "tile")
        return super().__new__(cls, code)

    @property
    def base(self):
        return self.replace("0", "5")


@dataclass(frozen=True, slots=True)
class Frame:
    seq: int
    captured_ms: int
    rect: tuple[int, int, int, int]
    dpi: int
    valid: bool
    pixels: bytes | None = field(default=None, repr=False)

    def __post_init__(self):
        integer(self.seq, 0)
        integer(self.captured_ms, 0)
        integer(self.dpi, 1)
        check(type(self.rect) is tuple and len(self.rect) == 4, "rect")
        for i, n in enumerate(self.rect):
            integer(n, 1 if i >= 2 else None)
        check(type(self.valid) is bool, "valid")
        if self.valid:
            check(type(self.pixels) is bytes and
                  len(self.pixels) == 3 * self.rect[2] * self.rect[3], "bgr")
        else:
            check(self.pixels is None, "invalid_pixels")


class Observation(Record):
    frame_seq: int
    region: str
    value: object
    confidence: float
    calibration_id: str

    __slots__ = ()

    @staticmethod
    def validate(d):
        fields(d, "frame_seq region value confidence calibration_id")
        integer(d["frame_seq"], 0)
        label(d["region"])
        label(d["calibration_id"])
        probability(d["confidence"])
