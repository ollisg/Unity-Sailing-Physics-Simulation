"""Limits for the strong-wind reach check, from the ILCA 7 race legs only (no sim output is read).

Written 2026-12-19, before any fix to the hull above 9 kn. For each speed-test reach (18 and 20 kn at 90, 105, 120 deg):
legs whose course angle is within +-10 deg and whose wind (mean of the server's min and max) is within +-1 kn,
typed-in winds left out. Reference = median of the legs' fleet-median SOG; spread = sd of those medians.
Limit: from (reference - 1 sd) to (reference + 5 %). Graded only where 6 or more races are in the bin.
Run: python3 tools/strong_reach_limits.py  ->  ReferenceData/strong_reach_limits.csv
"""
import csv, statistics as st
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "ReferenceData" / "sap_ilca7_race_legs.csv"
OUT = ROOT / "ReferenceData" / "strong_reach_limits.csv"
TWA_TOL, TWS_TOL, MIN_RACES, UPPER = 10.0, 1.0, 6, 0.05


def num(x):
    try:
        return float(x)
    except (TypeError, ValueError):
        return None


rows = list(csv.DictReader(l for l in open(SRC) if not l.startswith("#")))
out = []
for tws in (18, 20):
    for twa in (90, 105, 120):
        sel = [r for r in rows if r["wind_typed"] != "1"
               and num(r["course_twa_deg"]) is not None and abs(num(r["course_twa_deg"]) - twa) <= TWA_TOL
               and num(r["tws_lo_kn"]) is not None and num(r["tws_hi_kn"]) is not None
               and abs((num(r["tws_lo_kn"]) + num(r["tws_hi_kn"])) / 2 - tws) <= TWS_TOL
               and num(r["sog_median_kn"])]
        v = [num(r["sog_median_kn"]) for r in sel]
        races = len({(r["regatta"], r["race"]) for r in sel})
        ref, sd = st.median(v), st.pstdev(v)
        out.append(dict(tws_kn=tws, twa_deg=twa, legs=len(v), races=races, ref_kn=round(ref, 2), sd_kn=round(sd, 2),
                        lo_kn=round(ref - sd, 2), hi_kn=round(ref * (1 + UPPER), 2),
                        graded=int(races >= MIN_RACES)))
with open(OUT, "w", newline="") as f:
    f.write("# Strong-wind reach limits, made by tools/strong_reach_limits.py from sap_ilca7_race_legs.csv. Fixed 2026-12-19,\n"
            "# before the hull fix above 9 kn. graded=0: fewer than 6 races in the bin, shown only.\n")
    w = csv.DictWriter(f, fieldnames=list(out[0]))
    w.writeheader()
    w.writerows(out)
for r in out:
    print(r)
