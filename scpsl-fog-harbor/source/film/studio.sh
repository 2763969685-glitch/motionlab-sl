#!/bin/bash
# The geometry comes from the live C# plugin linked against local test wrappers.
# Work in the film directory so the Metal library can load its source.
set -euo pipefail
cd "$(dirname "$0")"
out=${1:-Studio.mp4}
mkdir -p ../obj
dotnet run -c Release --project simulator -- ../obj/stage.bin
bash build.sh
STUDIO_TAPE=../obj/stage.bin ./Film 1920 1080 30 0 645 4 | ffmpeg -loglevel error -nostdin -y \
 -thread_queue_size 16 -f rawvideo -pixel_format rgba -video_size 1920x1080 -framerate 30 -i pipe:0 \
 -i audio/master.wav -map 0:v:0 -map 1:a:0 -vf "scale=out_color_matrix=bt709:out_range=tv:flags=lanczos+accurate_rnd,format=yuv420p" \
 -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:v libx264 -preset fast -crf 16 -g 60 \
 -c:a aac -b:a 224k -ar 48000 -movflags +faststart -metadata title="雾港  /  插件舞台仿真" "$out"
