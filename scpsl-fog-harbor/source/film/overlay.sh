#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
clean=${1:-FogHarbor.mp4}
out=${2:-FogHarbor-HUD.mp4}
data=${3:-../obj/frames.json}
clang++ -std=c++17 -O3 -fobjc-arc -framework Foundation -framework CoreText -framework CoreGraphics Captions.mm -o Captions
./Captions "$data" | ffmpeg -hide_banner -y -loglevel error -nostdin -i "$clean" \
 -thread_queue_size 24 -f rawvideo -pix_fmt rgba -video_size 1920x1080 -framerate 12 -i pipe:0 \
 -filter_complex "[0:v][1:v]overlay=0:0:format=yuv420:eof_action=repeat[v]" -map "[v]" -map 0:a:0 \
 -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:v libx264 -preset fast -crf 16 -g 120 \
 -c:a copy -movflags +faststart -metadata title="雾港  /  E-11" "$out"
