#!/usr/bin/env bash
# Installs an APK on the running emulator and uses it (ci/app-test/android.spec.ts). After prepare.sh.
#   ci/android-app/run.sh <apk>
set -euo pipefail
apk=$(realpath "${1:?usage: ci/android-app/run.sh <apk>}")
cd "$(dirname "$0")/../../Tests/Playwright"; mkdir -p app-shots
adb install "$apk"
adb shell wm size 2560x1600; adb shell wm density 240     # a tablet: the editor shows its panels side by side, as the helpers expect
adb logcat -c; rc=0
KMILA_FUNC_TIME_FACTOR=4 npx playwright test -c playwright.app.config.ts android || rc=$?
adb logcat -d > app-shots/logcat.txt
[ $rc = 0 ] || { echo "what Android logged about it:"; grep -E "FATAL|mono-rt|Could not load library|has died" app-shots/logcat.txt | head -30 || echo "  nothing about a crash"; }
exit $rc
