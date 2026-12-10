# Altea 2025 races

Copa de España ILCA 7 2025, Altea, 19 to 21 September, 9 races. Choose with `Tools > Race`, press Play
(`Levels/RaceDay.cs`; nothing in the scene changes; `Off` returns to the sample seabed).

| What | Source | Basis |
|---|---|---|
| Tracks (position, ~3 s) | TracTrac, via github.com/OrionGG/ilca-spain2025-sail-analyzer (no licence: not committed) | measured |
| Gun, wind direction and shifts | fleet speeds and tacking headings | inferred |
| Marks, start line | where the fleet rounded and started | inferred |
| Finish | fleet position 100 s after the last gate | assumed |
| Wind speed (5 to 10.5 kn) | between Open-Meteo models and the fleet's speed in the sim's speed test | **chosen, not measured** |
| Land | IGN Spain MDT25, © Instituto Geográfico Nacional, CC BY 4.0 | measured, 25 m |
| Depth | EMODnet Bathymetry, EMODnet Bathymetry Consortium, CC BY 4.0 | ~115 m grid |
| Depth within 150 m of shore | 0.3 m rising as (d/150)^(2/3) | assumed |

Not included: current, measured waves, the other boats. Do not use the wind speed to validate boat speed.

## Rebuild

Clone the tracks into `ResearchMaterial/altea2025/repo`, download both grids to one folder, then run the scripts.

    curl "https://servicios.idee.es/wcs-inspire/mdt?service=WCS&version=2.0.1&request=GetCoverage&coverageId=Elevacion4258_25&subset=Lat(38.53,38.66)&subset=Long(-0.10,0.06)&format=application/asc" -o mdt.asc
    curl "https://ows.emodnet-bathymetry.eu/wcs?service=WCS&version=2.0.1&request=GetCoverage&coverageId=emodnet__mean&subset=Lat(38.53,38.66)&subset=Long(-0.10,0.06)&format=text/plain" -o emod.txt
    python3 -I tools/altea_terrain.py mdt.asc emod.txt Assets/Resources/Race/altea_height.bytes
    python3 -I tools/race_conditions.py ResearchMaterial/altea2025/repo results.json Assets/Resources/Race/altea_races.json
