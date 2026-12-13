#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p ../release
dotnet run --project export/Export.csproj -c Release
bash renderer/build.sh renderer/preview
renderer/preview scene.json 1920 1080 0 636 | ffmpeg -loglevel error -y \
 -f rawvideo -pixel_format rgba -video_size 1920x1080 -framerate 24 -i - -i echo.wav \
 -map 0:v -map 1:a -vf 'scale=in_range=full:out_range=tv:out_color_matrix=bt709,format=yuv420p' \
 -color_primaries bt709 -color_trc bt709 -colorspace bt709 -c:v libx264 -preset fast -crf 16 \
 -c:a aac -b:a 224k -ar 48000 -movflags +faststart \
 -metadata title='回响 07 · 第一人称舞台模拟' ../release/EchoEntry-3D.mp4
