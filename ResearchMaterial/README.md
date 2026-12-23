# Research material

Local research files for the thesis. **This repository is public**, so only the author's own analysis outputs and a bibliography are tracked in git (see the rules at the end of the root `.gitignore`). Everything else here exists only on the author's disk and must be backed up separately.

| File | What it is | In git |
| --- | --- | --- |
| `Taylor_Thesis_accepted_corrections_e_thesis.pdf` | Third-party thesis (about 96 MB) | No |
| `Day_Nixon_IJSCT_2014_Measurement_and_prediction_of_the_resistance_of_a_laser_sailing.pdf` | Paper: resistance of a Laser dinghy | No |
| `Day_OE_2017_Performance_prediction_for_sailing_dinghies.pdf` | Paper: performance prediction for sailing dinghies | No |
| `Wind-Tunnel Investigation of the ILCA 7.pdf` | Wind-tunnel study of the ILCA 7 | No |
| `0windilca7fall.gif` | Capsize video used for comparison (about 31 MB) | No |
| `Lopulliset-testitulokset-2026-12-23/` | **Final test results for the thesis**: summaries, reports, data, figures, scripts. Start from its `LUEMINUT.md`. Keep and back up | No |
| `videos/` | Films the tests play beside the simulation, put there by the author | No |
| `Suunnitelma-1.pdf` | The author's thesis plan | No (private) |
| `1. Insinöörityöohjeet 2023-1.pdf` | Engineering thesis instructions | No |
| `_gif_analysis/capsize_*comparison.png`, `heel_video.csv` | Own analysis: simulated capsize compared with the video, and heel angle read from it | Yes |
| `_gif_analysis/sheet_*.jpg`, `masks.jpg` | Frames cut from the video while analysing it | No |

## Figure map

Which figure comes from which data. Fill in as figures are used in the thesis.

| Figure | Data | Script | Notes |
| --- | --- | --- | --- |
| `capsize_*comparison.png` | `heel_video.csv` (from the GIF) and `BuoyancyTests/capsize_sim*.csv` | Not found: the script that produced these is missing | Rewrite and put it in `analysis/` so the figures can be regenerated |

## Bibliography

Keep citations in `references.bib` in this folder (tracked). Keep the PDFs in a reference manager and in the backup, not in git.

## Backup checklist

- [ ] Second copy of this folder on another drive or cloud folder
- [ ] PDFs also in a reference manager
- [ ] Copy of the GIF (the original source is not recorded here; add the link)
