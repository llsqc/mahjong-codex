"""Local interactive capture probe. Never print captions or pixel data."""
import argparse
import time

from .windows import WindowSource, windows, physical, client_rect, w


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("client", choices=["steam", "web"])
    parser.add_argument("--region", type=int, nargs=4, metavar=("X", "Y", "W", "H"))
    parser.add_argument("--count", type=int, default=10)
    args = parser.parse_args()
    if args.client == "web" and not args.region:
        parser.error("web requires --region in physical client pixels")
    choices = windows()
    for i, item in enumerate(choices, 1):
        print(i, "PID", item.pid, "HWND", hex(item.hwnd))
    index = int(input("Select number after verifying PID and HWND (0 cancels): "))
    if not 1 <= index <= len(choices):
        return
    item = choices[index-1]
    with physical():
        r = w.RECT()
        if not client_rect(item.hwnd, r):
            return
        base = r.right, r.bottom
    print("Client size", base, "Starting in 3s. Keep the selected table visible.")
    src = WindowSource(item, region=args.region, base=base)
    try:
        time.sleep(3)
        for _ in range(args.count):
            start = time.perf_counter()
            f = src.read()
            elapsed = (time.perf_counter()-start)*1000
            print(f.seq, f.reason or "ok", f.dpi, f.rect[2:], round(elapsed, 2), "ms")
            if f.reason in ("identity", "lost"):
                break
            time.sleep(.5)
    finally:
        src.close()


if __name__ == "__main__":
    main()
