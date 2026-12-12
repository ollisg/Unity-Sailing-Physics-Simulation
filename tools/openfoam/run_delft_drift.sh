#!/bin/bash
# One Delft Sysser 1 drift run (10 m, sea water, whole hull at a slant to the flow) on the coarse grid.
#   tools/openfoam/run_delft_drift.sh RUN_NAME FROUDE SINK_MM TRIM_DEG YAW_DEG [NP [HEEL_DEG]]
# HEEL_DEG rolls the hull so the side that meets the flow (the leeward side) goes down, at the upright pose's displaced volume.
# Pose from ReferenceData/dsyhs_sysser01_full_scale.csv. About 150k cells (52 x 30 x 16 background). Forces are for the whole
# boat (no symmetry cut): read them with tools/openfoam/read_drift.py. Needs OpenFOAM (README.md) and Blender's Python.
set -e
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
OF=~/Applications/OpenFOAM-v2606.app/Contents/Resources/etc/openfoam
BL="/Applications/Blender.app/Contents/Resources/5.2/python/bin/python3.13"
N=$1; FN=$2; SINK=$3; TRIM=$4; YAW=$5; NP=${6:-8}; HEEL=${7:-0}
mkdir -p ~/openfoam-runs && cd ~/openfoam-runs
rm -rf $N && mkdir -p $N/constant/triSurface && cp -r "$REPO/tools/openfoam/delft_drift_case/0.orig" "$REPO/tools/openfoam/delft_drift_case/system" $N/ && cp "$REPO"/tools/openfoam/delft_drift_case/constant/* $N/constant/
"$BL" -B "$REPO/tools/openfoam/make_delft_stl.py" "$REPO/Assets/Graphics/Models/DSYHS/Sysser01.obj" $N/constant/triSurface/hull.stl 6.25 $SINK $TRIM $YAW full $HEEL > $N/log.stl 2>&1
U=$(python3 -c "print(round($FN*(9.81*10.0)**0.5,4))")
sed -i '' "s/^Umean .*/Umean $U;/; s/^mUmean .*/mUmean $U;/" $N/0.orig/U
sed -i '' "s/^numberOfSubdomains .*/numberOfSubdomains $NP;/" $N/system/decomposeParDict
cd $N
"$OF" -c 'blockMesh > log.blockMesh 2>&1 && snappyHexMesh -overwrite > log.snappy 2>&1; checkMesh > log.checkMesh 2>&1; cp -r 0.orig 0 && setFields > log.setFields 2>&1 && decomposePar -force > log.decompose 2>&1'
python3 -u "$REPO/tools/openfoam/run_case.py" ~/openfoam-runs/$N --np $NP --max 5000 | tee log.runcase
