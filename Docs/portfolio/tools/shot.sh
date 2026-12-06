#!/bin/bash
# 포트폴리오 캡처 한 장 (가상 리그). usage: shot.sh <이름> <HomeSceneTools 인자...>
# 결과: Docs/portfolio/tools/out/<이름>.png (+ .log). UNITY_EXE가 없으면 기본 설치 경로.
HERE="$(cd "$(dirname "$0")" && pwd)"
W="$(git -C "$HERE" rev-parse --show-toplevel)"
OUT="$HERE/out"; mkdir -p "$OUT/$(dirname "$1")"
UNITY="${UNITY_EXE:-/c/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe}"
name=$1; shift
start=$(date +%s)
"$UNITY" -batchmode -quit -projectPath "$W/unity" \
  -executeMethod Basketball.Unity.Editor.HomeSceneTools.CaptureFromCommandLine \
  -homeShot "$OUT/$name.png" -shotPack fictional -logFile "$OUT/$name.log" "$@"
echo "$name exit=$? $(( $(date +%s) - start ))s"
