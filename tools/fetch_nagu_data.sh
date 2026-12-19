#!/bin/bash
# Downloads the two data files for the Nagu / Parainen (Turku archipelago) level into ResearchMaterial/nagu:
#   coast.json  the coastline (islands and mainland) from OpenStreetMap, (c) OpenStreetMap contributors, ODbL
#   emod.txt    mean water depth from EMODnet Bathymetry, EMODnet Bathymetry Consortium, CC BY 4.0 (about 115 m grid)
# The box is a little larger than the 10 km square the level uses. Run from the project folder:  bash tools/fetch_nagu_data.sh
# Overpass answers 406 to a request without a named User-Agent, so one is sent; a second server is tried if the first one fails.
cd "$(dirname "$0")/.."
mkdir -p ResearchMaterial/nagu
S=60.13; N=60.23; W=21.80; E=22.00
UA="SailingPhysicsSimulation-thesis/1.0"
QUERY="[out:json][timeout:90];way[\"natural\"=\"coastline\"]($S,$W,$N,$E);out geom;"

echo "1/2 coastline (OpenStreetMap)"
ok=0
for server in https://overpass-api.de/api/interpreter https://overpass.kumi.systems/api/interpreter; do
  code=$(curl -sS --max-time 150 -A "$UA" -H "Accept: */*" --data-urlencode "data=$QUERY" "$server" -o ResearchMaterial/nagu/coast.json -w "%{http_code}")
  echo "   $server -> HTTP $code"
  if [ "$code" = "200" ]; then ok=1; break; fi
done
[ $ok = 1 ] || { echo "coastline FAILED (see the HTTP codes above)"; rm -f ResearchMaterial/nagu/coast.json; }

echo "2/2 depth (EMODnet)"
code=$(curl -sS --max-time 150 -A "$UA" -H "Accept: */*" \
  "https://ows.emodnet-bathymetry.eu/wcs?service=WCS&version=2.0.1&request=GetCoverage&coverageId=emodnet__mean&subset=Lat($S,$N)&subset=Long($W,$E)&format=text/plain" \
  -o ResearchMaterial/nagu/emod.txt -w "%{http_code}")
echo "   EMODnet -> HTTP $code"
[ "$code" = "200" ] || { echo "depth FAILED"; head -c 400 ResearchMaterial/nagu/emod.txt; echo; rm -f ResearchMaterial/nagu/emod.txt; }

ls -l ResearchMaterial/nagu
