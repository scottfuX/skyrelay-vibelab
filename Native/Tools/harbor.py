"""Summarise HarborTrials CSV output and check the real-time input budget."""

import csv
import re
import statistics
import sys
from collections import Counter


def describe(rows, name):
    def mean(field):
        valid = [float(r[field]) for r in rows if float(r[field]) >= 0]
        return round(statistics.mean(valid), 2) if valid else "-"

    def wins(period):
        return sum(r["result"] == "Won" and float(r["interval"]) == period for r in rows)

    outcomes = Counter(r["result"] for r in rows)
    print(name, len(rows), "wins(2,2.5,3,variable)", [wins(p) for p in (2, 2.5, 3, 0)],
          "w/l/t", outcomes["Won"], outcomes["Lost"], outcomes["Playing"],
          "time,launch,contact,loss,peak,multi,gap",
          *(mean(k) for k in "seconds firstLaunch firstContact firstLoss maxAlerts multiSeconds meanGap".split()),
          "behind/recover/win", sum(r["behind"] == "True" for r in rows),
          sum(r["recovered"] == "True" for r in rows),
          sum(r["behind"] == "True" and r["result"] == "Won" for r in rows))


for path in sys.argv[1:]:
    with open(path, encoding="utf-8") as stream:
        data = list(csv.DictReader(stream))
    print(path, len(data))
    for row in data:
        times = [round(float(s)*10) for s in re.findall(r" (\d+\.\d+):(?!R)", row["trace"])]
        assert times[0] == 0 and all(20 <= b-a <= 30 for a,b in zip(times, times[1:])), row
    for group, start, end in [("main",101,8537), ("validation",24701,24725), ("variable",91337,91361)]:
        subset = [r for r in data if start <= int(r["seed"]) < end]
        if not subset:
            continue
        for style, name in enumerate(("defend","invest","raid")):
            describe([r for r in subset if int(r["style"]) == style], group+"-"+name)
        describe(subset, group)
