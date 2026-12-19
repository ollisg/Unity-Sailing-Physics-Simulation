#!/bin/bash
# Downloads the two data files for the Nagu / Parainen (Turku archipelago) level into ResearchMaterial/nagu:
#   coast.json  the coastline (islands and mainland) from OpenStreetMap, (c) OpenStreetMap contributors, ODbL
#   emod.txt    mean water depth from EMODnet Bathymetry, EMODnet Bathymetry Consortium, CC BY 4.0 (about 115 m grid)
# The box is a little larger than the 10 km square the level uses. Run from the project folder:  bash tools/fetch_nagu_data.sh
set -e
cd "$(dirname "$0")/.."
mkdir -p ResearchMaterial/nagu
S=60.13; N=60.23; W=21.80; E=22.00
curl -f -sS --max-time 120 --data-urlencode "data=[out:json][timeout:90];way[\"natural\"=\"coastline\"]($S,$W,$N,$E);out geom;" \
  https://overpass-api.de/api/interpreter -o ResearchMaterial/nagu/coast.json
curl -f -sS --max-time 120 \
  "https://ows.emodnet-bathymetry.eu/wcs?service=WCS&version=2.0.1&request=GetCoverage&coverageId=emodnet__mean&subset=Lat($S,$N)&subset=Long($W,$E)&format=text/plain" \
  -o ResearchMaterial/nagu/emod.txt
ls -l ResearchMaterial/nagu
