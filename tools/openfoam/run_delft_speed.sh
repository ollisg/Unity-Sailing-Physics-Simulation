#!/bin/bash
# One Delft Sysser 1 run (10 m, sea water) at a Froude number and the tank's pose, on the coarse grid (about 77k cells).
#   tools/openfoam/run_delft_speed.sh RUN_NAME FROUDE SINK_MM TRIM_DEG_BOW_UP [NX NY NZ_BELOW NZ_ABOVE CORES]
# The optional background-grid cell counts (default 52 15 10 6, 4 cores: about 77k cells) set the grid size: the cell
# sizes everywhere scale with them (73 21 14 8 gives about 215k, 103 30 20 12 about 620k, 8 cores).
# Pose from ReferenceData/dsyhs_sysser01_full_scale.csv (z_mm_down is negative for down; theta is bow down). Needs the
# OpenFOAM app (see README.md) and Blender (Python with numpy). The run folder goes to ~/openfoam-runs.
set -e
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
OF=~/Applications/OpenFOAM-v2606.app/Contents/Resources/etc/openfoam
BL="/Applications/Blender.app/Contents/Resources/5.2/python/bin/python3.13"
N=$1; FN=$2; SINK=$3; TRIM=$4
NX=${5:-52}; NY=${6:-15}; NZL=${7:-10}; NZH=${8:-6}; NP=${9:-4}
mkdir -p ~/openfoam-runs && cd ~/openfoam-runs
rm -rf $N && mkdir -p $N/constant/triSurface && cp -r "$REPO/tools/openfoam/delft_case/0.orig" "$REPO/tools/openfoam/delft_case/system" $N/ && cp "$REPO"/tools/openfoam/delft_case/constant/* $N/constant/
"$BL" -B "$REPO/tools/openfoam/make_delft_stl.py" "$REPO/Assets/Graphics/Models/DSYHS/Sysser01.obj" $N/constant/triSurface/hull.stl 6.25 $SINK $TRIM > $N/log.stl 2>&1
U=$(python3 -c "print(round($FN*(9.81*10.0)**0.5,4))")
sed -i '' "s/^Umean .*/Umean $U;/; s/^mUmean .*/mUmean $U;/" $N/0.orig/U
sed -i '' "s/(52 15 10)/($NX $NY $NZL)/; s/(52 15 6)/($NX $NY $NZH)/" $N/system/blockMeshDict
sed -i '' "s/^numberOfSubdomains .*/numberOfSubdomains $NP;/" $N/system/decomposeParDict
cd $N
"$OF" -c 'blockMesh > log.blockMesh 2>&1 && snappyHexMesh -overwrite > log.snappy 2>&1; checkMesh > log.checkMesh 2>&1; cp -r 0.orig 0 && setFields > log.setFields 2>&1 && decomposePar -force > log.decompose 2>&1'
python3 -u "$REPO/tools/openfoam/run_case.py" ~/openfoam-runs/$N --np $NP --max 5000 | tee log.runcase
