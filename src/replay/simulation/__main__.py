import json

from . import simulate
from .scenarios import LENGTH


def main():
    for fmt in LENGTH:
        report = simulate(fmt, "synthetic-" + fmt)
        metrics = report.pop("metrics")["overall"]
        print(json.dumps(dict(report, simulation=True, opportunities=metrics["opportunities"],
                              counts=metrics["counts"]), ensure_ascii=True))


if __name__ == "__main__":
    main()
