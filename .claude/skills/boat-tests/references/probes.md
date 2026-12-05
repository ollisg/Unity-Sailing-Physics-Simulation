# Probes (ungraded diagnostics)

Same preflight, screen rules and log rule as in `../SKILL.md`. Start from edit mode: a flag file in `BuoyancyTests/`
followed by Play, or the item under `Tools > Boat > Tests`. Keep only one flag file in place.
Case definitions are in `docs/test-suite.md`.

Evidence below is tracked output and code. None of these were run while writing this skill.

| Probe | Flag file and content | Time | Output | State |
|---|---|---|---|---|
| Helm probe | `run_helm.flag`: any text | about 5 min | `helm_report.txt`, `helm.csv`, `helm_series.csv` | ran 2026-12-04 |
| Helm assumption sweeps | `run_helm.flag`: `3` | about 7 min | `helm3_report.txt`, `helm3.csv` | ran 2026-12-04 |
| Helm slow-boat variants | `run_helm.flag`: `2` | about 2.5 min | `helm2_*` | last output predates a probe correction |
| Held-boat forces | `run_captive.flag`: any | about 2.5 min | `captive_report.txt`, `captive.csv` | ran 2026-12-04 |
| Sailing probe | `run_probe.flag`, see below | 40 s run | `sailing_probe<tag>.csv`, report, `sailing_probe_modes.csv` | not run since the 2026-12-04 physics changes |
| Capsize drill | menu only | not recorded | `capsize_sim_lerp.csv` | not run since later changes |

- Helm and sailing probes take the scene's Wind Gradient. Held-boat forces forces it on.
- Sailing probe flag: `<1 waves | 2 flat> [verticalDrag, -1 keep] [columns|plane] [wind m/s] [from deg] [sheet deg]
  [old|new] [gradient|uniform] [wing|cloth] [hold|trim]`. Wind, direction and sheet apply only if all three are given.
  `gradient` does not switch the gradient on; `uniform` switches it off. The file name leaves out the sheet angle, so
  such runs overwrite each other. In the code, wind speed and hike are not restored afterwards.
- `hydro_waves_only.flag` is a switch, not a start: delete it after use.
- Performance probe: `docs/performance.md`. Not re-run since 2026-12-02.
- A menu probe chosen while already in Play appears, from the code, to wait for the next Play (not tried).
