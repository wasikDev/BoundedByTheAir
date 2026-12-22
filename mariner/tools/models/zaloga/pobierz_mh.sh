#!/bin/sh
# Pobiera siatkę bazową i cele MakeHuman (zasoby CC0 1.0) do katalogu $1 (domyślnie /tmp/net/mh). Kodu MakeHuman (AGPL) nie używamy.
set -e
D=${1:-/tmp/net/mh}; U=https://raw.githubusercontent.com/makehumancommunity/makehuman/master/makehuman/data
g() { mkdir -p "$D/$(dirname "$1")"; [ -s "$D/$1" ] || curl -fsSL -o "$D/$1" "$U/$1"; }
g rigs/default.mhskel; g rigs/default_weights.mhw; g eyes/materials/brown_eye.png
g eyes/low-poly/low-poly.obj; g eyes/high-poly/high-poly.obj; g eyes/high-poly/high-poly.mhclo; g modifiers/modeling_modifiers.json
[ -s "$D/base.obj" ] || curl -fsSL -o "$D/base.obj" "$U/3dobjs/base.obj"
for s in young old; do g targets/macrodetails/caucasian-male-$s.target
 for m in averagemuscle maxmuscle minmuscle; do for w in minweight averageweight maxweight; do g targets/macrodetails/universal-male-$s-$m-$w.target; done; done; done
g targets/head/head-age-decr.target
g targets/head/head-age-incr.target
g targets/head/head-fat-decr.target
g targets/head/head-fat-incr.target
g targets/head/head-oval.target
g targets/head/head-round.target
g targets/head/head-rectangular.target
g targets/head/head-square.target
g targets/head/head-triangular.target
g targets/head/head-diamond.target
g targets/head/head-scale-depth-incr.target
g targets/head/head-scale-horiz-decr.target
g targets/head/head-scale-horiz-incr.target
g targets/head/head-scale-vert-incr.target
g targets/nose/nose-hump-incr.target
g targets/nose/nose-hump-decr.target
g targets/nose/nose-curve-convex.target
g targets/nose/nose-curve-concave.target
g targets/nose/nose-scale-vert-incr.target
g targets/nose/nose-scale-vert-decr.target
g targets/nose/nose-scale-horiz-incr.target
g targets/nose/nose-scale-horiz-decr.target
g targets/nose/nose-point-up.target
g targets/nose/nose-point-down.target
g targets/nose/nose-width1-incr.target
g targets/nose/nose-volume-incr.target
g targets/nose/nose-volume-decr.target
g targets/nose/nose-greek-incr.target
g targets/chin/chin-width-incr.target
g targets/chin/chin-width-decr.target
g targets/chin/chin-cleft-incr.target
g targets/chin/chin-prominent-incr.target
g targets/chin/chin-height-incr.target
g targets/chin/chin-height-decr.target
g targets/chin/chin-bones-incr.target
g targets/mouth/mouth-scale-horiz-incr.target
g targets/mouth/mouth-scale-horiz-decr.target
g targets/mouth/mouth-lowerlip-volume-decr.target
g targets/mouth/mouth-upperlip-volume-decr.target
g targets/mouth/mouth-angles-up.target
g targets/mouth/mouth-laugh-lines-out.target
g targets/cheek/l-cheek-bones-incr.target
g targets/cheek/r-cheek-bones-incr.target
g targets/cheek/l-cheek-volume-decr.target
g targets/cheek/r-cheek-volume-decr.target
g targets/cheek/l-cheek-volume-incr.target
g targets/cheek/r-cheek-volume-incr.target
g targets/ears/l-ear-wing-incr.target
g targets/ears/r-ear-wing-incr.target
g targets/ears/l-ear-scale-incr.target
g targets/ears/r-ear-scale-incr.target
g targets/eyes/l-eye-scale-decr.target
g targets/eyes/r-eye-scale-decr.target
g targets/eyes/l-eye-eyefold-down.target
g targets/eyes/r-eye-eyefold-down.target
g targets/eyes/l-eye-height2-decr.target
g targets/eyes/r-eye-height2-decr.target
g targets/eyes/l-eye-bag-incr.target
g targets/eyes/r-eye-bag-incr.target
g targets/eyebrows/eyebrows-trans-down.target
g targets/eyebrows/eyebrows-trans-forward.target
g targets/eyebrows/eyebrows-angle-down.target
g targets/neck/neck-scale-horiz-incr.target
g targets/torso/torso-vshape-incr.target
