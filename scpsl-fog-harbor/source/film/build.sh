#!/bin/bash
set -eu
cd "$(dirname "$0")"
clang++ "$@" -fobjc-arc -O3 -std=c++17 -Wno-c++11-narrowing -framework Metal -framework Foundation -framework CoreGraphics -framework CoreText Film.mm -o Film
