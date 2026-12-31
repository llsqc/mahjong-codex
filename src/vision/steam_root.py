"""A single checkout-local calibration store, independent of the current directory."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "scratch" / "calibration" / "steam-v1"
