#!/bin/sh
# Usage: compare.sh <app-capture.png> <figma-frame-2x.png> <out-name> [figma-y-offset-px-at-1x]
# The app capture is the 411x823 client area from capture.ps1 (a 413x855 window shot is cropped).
# Writes <out>_side.png (app | figma) and <out>_overlay.png (50/50 blend) next to this script.
APP="$1"; FIG="$2"; OUT="$3"; FY="${4:-0}"; DIR="$(dirname "$0")"
W=$(ffprobe -v error -show_entries stream=width -of csv=p=0 "$APP"); H=$(ffprobe -v error -show_entries stream=height -of csv=p=0 "$APP")
if [ "$W" = "413" ]; then CROP="crop=411:823:1:32,"; else CROP="crop=411:823:0:$((H-823)),"; fi
# Figma frame at 1x, placed at FY on a 411x823 canvas (sheets/popups are smaller than the screen)
FIGF="[1]scale=iw/2:ih/2,format=rgba[fs];color=c=0xF5F5F5:s=411x823[bg];[bg][fs]overlay=(W-w)/2:${FY},format=rgb24[f]"
ffmpeg -v error -y -i "$APP" -i "$FIG" -filter_complex "[0]${CROP}format=rgb24[a];${FIGF};[a][f]hstack" -frames:v 1 "$DIR/${OUT}_side.png"
ffmpeg -v error -y -i "$APP" -i "$FIG" -filter_complex "[0]${CROP}format=rgb24[a];${FIGF};[a][f]blend=all_mode=average" -frames:v 1 "$DIR/${OUT}_overlay.png"
echo "$DIR/${OUT}_side.png $DIR/${OUT}_overlay.png"
