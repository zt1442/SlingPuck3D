#!/usr/bin/env bash
# Retry-tolerant Unity Editor runner for SlingPuck3D.
# The 5-minute screenshot cron may hold the project lock; if an Editor is
# already running on this project, wait for it (up to ~120s) and then run once.
# If the Editor is still busy after the wait, exit 99 so the caller can retry
# once after a short wait instead of treating it as a hard failure.
# Usage: run-unity.sh [unity args...]   (e.g. -batchmode -nographics -quit -logFile x.log)
set -u
PROJECT="$HOME/workspace/unity-games/SlingPuck3D"
for i in $(seq 1 12); do
    if ! pgrep -f "Editor/Unity.*SlingPuck3D" >/dev/null 2>&1; then
        break
    fi
    echo "run-unity: Editor already running on SlingPuck3D, waiting... ($i/12)"
    sleep 10
done
if pgrep -f "Editor/Unity.*SlingPuck3D" >/dev/null 2>&1; then
    echo "run-unity: Editor still busy after wait — giving up (exit 99, retry later)."
    exit 99
fi
exec "$HOME/workspace/unity-hub/run-editor.sh" -projectPath "$PROJECT" "$@"
