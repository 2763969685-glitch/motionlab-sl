#!/bin/bash
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="${1:-"$here/render"}"
mkdir -p "$(dirname "$out")"
clang++ -std=c++17 -fobjc-arc -O3 -Wall -Wextra -Werror -Wno-unused-parameter -framework Metal -framework Foundation "$here/Renderer.mm" -o "$out"
