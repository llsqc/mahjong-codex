"""Compatibility entry point. New handoffs use restore_home.py."""
from restore_home import restore

if __name__ == "__main__":
    restore()
