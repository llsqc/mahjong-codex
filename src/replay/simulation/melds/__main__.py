import json

from . import run

if __name__ == "__main__":
    for record in run():
        print(json.dumps(record, sort_keys=True))
