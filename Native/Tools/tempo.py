"""Summarize paired BalanceTrials exports by stage and map, with timeouts separate."""
import csv
import json
import statistics
import sys
from pathlib import Path

maps = json.loads((Path(__file__).resolve().parents[1] /
                   "Assets/Skyrelay/Resources/Voyage.json").read_text())["maps"]
groups = {"风汐港": [0], "无对手": [1], "前期 2–7": range(2, 8),
          "中期 8–15": range(8, 16), "中期不含解围": range(8, 15),
          "后期 16–22": range(16, 23), "竞技 2–22": range(2, 23)}
groups.update({f'{i} {m["title"]}': [i] for i, m in enumerate(maps) if i >= 2})


def load(path):
    with open(path) as stream:
        rows = [r for r in csv.DictReader(stream) if r["case"] == "campaign"]
    keys = {(r["variant"], int(r["map"]), r["seed"]) for r in rows}
    seeds = {r["seed"] for r in rows}
    assert len(rows) == len(keys) == len(maps) * len(seeds) * 3
    assert all((v, i, s) in keys for s in seeds for i in range(len(maps))
               for v in ("none", "react", "rush"))
    return rows


def stats(rows, levels, variant):
    selected = [r for r in rows if r["variant"] == variant and int(r["map"]) in levels]
    done = [float(r["seconds"]) for r in selected if r["result"] in ("Won", "Lost")]
    wins = sum(r["result"] == "Won" for r in selected)
    duration = f"{statistics.median(done):.1f}" if done else "—"
    return f"{wins}/{len(done)-wins}/{len(selected)-len(done)} · {duration}"


if __name__ == "__main__":
    paths = [Path(name) for name in sys.argv[1:]]
    runs = [load(path) for path in paths]
    print("每格为蓝胜/负/超时 · 已结束局中位秒数。\n")
    for variant, title in (("react", "应对"), ("none", "不用牌"), ("rush", "抢出")):
        print("###", title, "\n")
        print("| 关卡 |", " | ".join(p.stem for p in paths), "|")
        print("|---|" + "---:|" * len(paths))
        for label, levels in groups.items():
            print("|", label, "|", " | ".join(stats(r, levels, variant) for r in runs), "|")
        print()
