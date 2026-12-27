#!/usr/bin/env bash
# Run on macOS with Xcode, CMake, .NET 10 and the Godot 4.6.3 .NET iOS template.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"
if [[ "$(uname -s)" != Darwin ]]; then
    echo "The iOS exporter requires Xcode on macOS." >&2
    exit 2
fi
engine="${GODOT4:-godot}"
xcrun --sdk iphoneos --show-sdk-path >/dev/null
xcrun --sdk iphonesimulator --show-sdk-path >/dev/null
build_native() {
    local rid="$1" sdk="$2" cpu="$3" dir="$root/build/ios/$1"
    local module build target
    for module in audio video; do
        build="$dir/cmake"
        if [[ "$module" == video ]]; then build="$dir/video"; fi
        target="yokko_${module}_native"
        cmake -S "native/$module" -B "$build" -G Xcode \
            -DCMAKE_SYSTEM_NAME=iOS -DCMAKE_OSX_SYSROOT="$sdk" -DCMAKE_OSX_ARCHITECTURES="$cpu" \
            -DCMAKE_OSX_DEPLOYMENT_TARGET=14.0 -DCMAKE_XCODE_ATTRIBUTE_CODE_SIGNING_ALLOWED=NO \
            -DCMAKE_ARCHIVE_OUTPUT_DIRECTORY_RELEASE="$dir" -DBUILD_TESTING=OFF
        cmake --build "$build" --config Release --target "$target" --parallel 4
        test -s "$dir/lib$target.a"
        xcrun lipo -verify_arch "$cpu" "$dir/lib$target.a"
    done
}
# The .NET exporter builds a device slice and both simulator slices of the XCFramework.
build_native ios-arm64 iphoneos arm64
build_native iossimulator-arm64 iphonesimulator arm64
build_native iossimulator-x64 iphonesimulator x86_64
target="$root/build/ios/YOKKO-Neko.zip"
"$engine" --headless --audio-driver Dummy --path game --export-release iOS "$target"
test -s "$target"
unzip -Z1 "$target" | grep -E '\.xcodeproj/project\.pbxproj$'
echo "$target"
