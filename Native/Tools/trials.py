"""Summarize Unity BalanceTrials CSV files. Pass multiple files for paired runs."""
import csv
import sys
from statistics import mean, median
from collections import Counter

for path in sys.argv[1:]:
    print(path)
    rows = list(csv.DictReader(open(path)))
    for key in sorted({(r['case'], r['variant']) for r in rows}):
        group = [r for r in rows if (r['case'], r['variant']) == key]
        if key[0] == 'campaign':
            done = [float(r['seconds']) for r in group if r['result'] in ['Won','Lost']]
            print(*key, Counter(r['result'] for r in group), 'median', median(done),
                  'casts', *(round(mean(int(r[k]) for r in group),2) for k in ['cast','enemyCast']),
                  'timeouts', Counter(r['map'] for r in group if r['result'] not in ['Won','Lost']))
        else:
            print(*key, *(sum(int(r['result']) for r in group if r['side']==s) for s in ['1','2']),
                  *(round(mean(float(r[k]) for r in group),2) for k in ['margin','seconds']))
