#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
target="${1:-FogHarbor.mp4}"
bash build.sh
./Film 1920 1080 60 0 1290 4 | ffmpeg -hide_banner -nostdin -loglevel warning -y \
 -f rawvideo -pixel_format rgba -video_size 1920x1080 -framerate 60 -i pipe:0 -i audio/master.wav \
 -map 0:v:0 -map 1:a:0 -vf "scale=out_color_matrix=bt709:out_range=tv:flags=lanczos+accurate_rnd,format=yuv420p" \
 -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:v libx264 -preset fast -crf 16 -g 120 \
 -c:a aac -b:a 256k -ar 48000 -movflags +faststart -metadata title="雾港 • FOG HARBOR" -metadata comment="Flight 04" "$target"
