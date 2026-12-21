# Reduce one assembled unit to a game-ready mesh + 4K atlas.
# usage: bash unit.sh Name Stem Tris        e.g. bash unit.sh Bat BST_BS_UNIT_Bat 70000
#   all units, three at a time:  awk '{print $1,$2,$3}' units.txt | xargs -P 3 -L 1 bash unit.sh
# Work files (several GB), logs and check renders go to $GR_WORK (default: ./_work next to this script, gitignored).
# Resumable through marker files in $GR_WORK/w/<Name>; delete them to redo a unit.
# Holes left by trimmed parts are closed afterwards with gcap.py (see its header).
n=$1
stem=$2
tris=$3
absdir() { (cd "$1" && { pwd -W 2>/dev/null || pwd; }); }
SD=$(absdir "$(dirname "$0")")
B=$(absdir "$SD/../..")
S=${GR_WORK:-$SD/_work}
BLENDER=${BLENDER:-/d/blender.exe}
O=$B/GameReady/$n
W=$S/w/$n
mkdir -p $O $W $S/shots $S/logs
LG=$S/logs/$n.log
if [ -f $W/done.v2 ]; then echo "SKIP $n"; exit 0; fi
BL="$BLENDER -b"
echo start > $LG
if [ ! -f $S/shots/${n}_orig_34.png ]; then $BL $B/$stem.blend -P $SD/oshot.py -- $n $S/shots >> $LG 2>&1; fi
if [ ! -f $W/prep.v2 ]; then $BL $B/$stem.blend -P $SD/gprep.py -- $W/prep.blend $W/inst.json >> $LG 2>&1 && echo ok > $W/prep.v2; fi
if [ ! -f $W/low.v2 ]; then
  $BL --factory-startup -P $SD/gvox.py -- $W/prep.blend $W/vox.blend $((tris*11/10)) >> $LG 2>&1
  $BL --factory-startup -P $SD/build2.py -- $W/vox.blend $W/low.blend $tris $W/inst.json >> $LG 2>&1 && echo ok > $W/low.v2
fi
$BL $B/$stem.blend -P $SD/bake.py -- $W/low.blend $W/bk.npz 4096 0/1 4 >> $LG 2>&1
$BL --factory-startup -P $SD/comp.py -- $W/bk.npz $O/T_$n >> $LG 2>&1
$BL --factory-startup -P $SD/gfinal.py -- $W/low.blend $W/inst.json $O ${stem}_GR $n $S/shots >> $LG 2>&1
if grep -q "CHK final" $LG; then
  echo ok > $W/done.v2
  echo "DONE $n $(grep -hE 'CHK final|CHK GEO|twice|inward|STALL' $LG | cut -c1-90 | tr '\n' ' ')"
else
  echo "FAIL $n $(grep -E 'Error|Traceback' $LG | tail -2)"
fi
