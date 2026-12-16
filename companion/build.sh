#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/classes"
javac -encoding UTF-8 -source 11 -target 11 -classpath "$ANDROID_JAR" -d "$work/classes" Main.java
"$TOOLS/d8" --lib "$ANDROID_JAR" --min-api 29 --output "$work" "$work"/classes/com/asydalwr/hmobileedite/companion/*.class
"$TOOLS/aapt" package -M AndroidManifest.xml -I "$ANDROID_JAR" -F "$work/app.zip"
(cd "$work" && "$TOOLS/aapt" add app.zip classes.dex)
"$TOOLS/zipalign" 4 "$work/app.zip" "$work/aligned.apk"
"$TOOLS/apksigner" sign --ks "$KEYSTORE" --ks-pass env:KS_PASS --out "$OUTPUT" "$work/aligned.apk"
"$TOOLS/apksigner" verify --verbose --print-certs "$OUTPUT"
