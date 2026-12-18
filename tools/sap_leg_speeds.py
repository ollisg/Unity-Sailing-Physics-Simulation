"""Per-leg race speeds of ILCA 7 (Laser Standard) fleets in strong wind, from SAP Sailing Analytics.

Reads the public, unauthenticated JSON API of sapsailing.com (regattas, wind summary, leaderboards, race times,
competitor legs) and writes one row per race leg: the race's wind (min and max of three fixes, as the server
reports it), the leg type and its course angle to the wind, and the fleet's average speed over ground on that leg.
No sailor names are written. Run: python3 tools/sap_leg_speeds.py [out.csv] [min_wind_kn]
Default output: ReferenceData/sap_ilca7_race_legs.csv, races whose lower wind bound is 10 kn or more.
"""
import csv, json, statistics as st, sys, time, urllib.parse, urllib.request
from pathlib import Path

API = "https://www.sapsailing.com/sailingserver/api/v1/"


def get(path):
    url = API + path
    for _ in range(3):
        try:
            return json.load(urllib.request.urlopen(url, timeout=90))
        except Exception:
            time.sleep(2)
    return None


def q(name):
    return urllib.parse.quote(name.replace("/", "__"))


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent.parent / "ReferenceData" / "sap_ilca7_race_legs.csv"
    min_wind = float(sys.argv[2]) if len(sys.argv) > 2 else 10.0
    regattas = [r["name"] for r in get("regattas") if r.get("boatclass") == "Laser Int."]
    rows = []
    for reg in regattas:
        ws = get(f"regattas/{q(reg)}/windsummary")
        if not isinstance(ws, list):
            continue
        wind = {(w["racecolumn"], w["fleet"]): w for w in ws
                if (w.get("trueLowerboundWindInKnots") or 0) >= min_wind and w.get("trueWindDirectionInDegrees") is not None}
        if not wind:
            continue
        lb = get(f"leaderboards/{q(reg)}")
        if not lb:
            continue
        for col in lb["trackedRacesInfo"]:
            for fleet in col["fleets"]:
                tr = fleet.get("trackedRace")
                w = wind.get((col["raceColumnName"], fleet["name"]))
                if not tr or not w:
                    continue
                race = tr["name"]
                times = get(f"regattas/{q(reg)}/races/{q(race)}/times")
                legs = get(f"regattas/{q(reg)}/races/{q(race)}/competitors/legs")
                if not times or not legs:
                    continue
                lo, hi, frm = w["trueLowerboundWindInKnots"], w["trueUppwerboundWindInKnots"], w["trueWindDirectionInDegrees"]
                typed = abs(hi - lo) < 1e-6 and abs(lo - round(lo)) < 0.05  # one round value: typed into the race log
                tl = times.get("legs") or []
                for i, leg in enumerate(legs["legs"]):
                    if i >= len(tl):
                        continue
                    done = [c for c in leg["competitors"] if c.get("finished") and c.get("averageSOG-kts")]
                    if len(done) < 5:
                        continue
                    sog = sorted(c["averageSOG-kts"] for c in done)
                    brg = tl[i]["bearing-deg"]
                    rows.append(dict(
                        regatta=reg, race=race, race_column=col["raceColumnName"], fleet=fleet["name"],
                        tws_lo_kn=round(lo, 1), tws_hi_kn=round(hi, 1), wind_from_deg=round(frm), wind_typed=int(typed),
                        leg=i + 1, leg_type=tl[i]["type"], course_twa_deg=round(abs((brg - frm + 180) % 360 - 180)),
                        boats=len(sog), sog_median_kn=round(st.median(sog), 2), sog_top10_kn=round(st.mean(sog[-10:]), 2),
                        maxsog_median_kn=round(st.median([c.get("maxSOG-kts") or 0 for c in done]), 2),
                        tacks_median=st.median(c.get("tacks", 0) for c in done),
                        jibes_median=st.median(c.get("jibes", 0) for c in done)))
                print(reg, "|", race, flush=True)
    with open(out, "w", newline="") as f:
        f.write("# ILCA 7 / Laser Standard race legs in strong wind, SAP Sailing Analytics public API (sapsailing.com),\n")
        f.write("# made by tools/sap_leg_speeds.py. GPS speed over ground (includes current, waves, kinetics, tacks and gybes).\n")
        f.write("# Wind: the server's race summary (min and max true wind of three fixes; source and height not given);\n")
        f.write("# wind_typed=1: one round value typed into the race log, not measured. course_twa: leg bearing to the wind.\n")
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        w.writerows(rows)
    print(len(rows), "legs ->", out)


if __name__ == "__main__":
    main()
