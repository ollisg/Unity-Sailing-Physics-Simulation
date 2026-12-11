# Probes (ungraded diagnostics)

Same preflight, screen rules and log rule as in `../SKILL.md`. Start from edit mode: a flag file in `TestResults/`
followed by Play, or the item under `Tools > Boat > Tests`. Keep only one flag file in place.
Case definitions are in `docs/test-suite.md`.

Evidence below is tracked output and code. None of these were run while writing this skill.

| Probe | Flag file and content | Time | Output | State |
|---|---|---|---|---|
| Helm probe | `run_helm.flag`: any text | about 5 min | `helm_report.txt`, `helm.csv`, `helm_series.csv` | ran 2026-12-10 (4.5 min; Play stays on, stop it) |
| Helm assumption sweeps | `run_helm.flag`: `3` | about 7 min | `helm3_report.txt`, `helm3.csv` | ran 2026-12-04 |
| Helm slow-boat variants | `run_helm.flag`: `2` | about 2.5 min | `helm2_*` | last output predates a probe correction |
| Held-boat forces | `run_captive.flag`: any | about 2.5 min | `captive_report.txt`, `captive.csv` | ran 2026-12-04 |
| Sailing probe | `run_probe.flag`, see below | 40 s run | `sailing_probe<tag>.csv`, report, `sailing_probe_modes.csv` | not run since the 2026-12-04 physics changes |
| Acceleration probe | `run_accel.flag`: any text | about 6 min (14 cases) | `accel_report.txt`, `accel.csv`, `accel_series.csv` | ran 2026-12-09 |
| Capsize drill | menu only | not recorded | `capsize_sim_lerp.csv` | not run since later changes |
| DSYHS tow, model / full size | `run_dsyhs.flag`: `1` / `2` | about 2 / 4.5 min | `dsyhs_tow_report.txt`, `dsyhs_tow_full_*` | full size ran 2026-12-11 from the start menu (Delft Sysser 1 > Tests > Tow the bare hull; tows the boat's prefab) |
| DSYHS tow with keel and rudder, model / full size | `run_dsyhs.flag`: `3` / `4`, or the Tools items | about 8 / 20 min | `dsyhs_appended_*`, `dsyhs_appended_full_*` | both ran 2026-12-11 (full size from the start menu; Play stays on, stop it) |

- Sailing probe flag: `<1 waves | 2 flat> [verticalDrag, -1 keep] [columns|plane] [wind m/s] [from deg] [sheet deg]
  [old|new] [wing|cloth] [hold|trim]`. Wind, direction and sheet apply only if all three are given. The file name leaves out the sheet angle, so
  such runs overwrite each other. In the code, wind speed and hike are not restored afterwards.
- `hydro_waves_only.flag` is a switch, not a start: delete it after use.
- Performance probe: `docs/performance.md`. Not re-run since 2026-12-02.
- A menu probe chosen while already in Play appears, from the code, to wait for the next Play (not tried).
