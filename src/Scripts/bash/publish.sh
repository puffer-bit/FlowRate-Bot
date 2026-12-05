#!/usr/bin/env bash
# Publishes the bot for Linux as dist/FlowRateBot-<version>-linux-<arch>.tar.gz: a FlowRateBot folder with the
# executable, self-contained (no .NET on the machine) and not AOT, next to appsettings.json and moderation-words.txt.
# Unpacked, it starts with ./FlowRateBot. The Docker image is made by docker compose or the Build workflow.
#
# Usage: ./publish.sh                 x64 and arm64
#        ./publish.sh x64             one architecture
set -euo pipefail

script=$(readlink -f "$0")
cd "$(dirname "$script")/../.."

PROJECT=Bot/Bot.Worker/Bot.Worker.csproj
DIST=$(cd .. && pwd)/dist

case "${1:-}" in
    -h|--help) sed -n '2,8p' "$script"; exit 0 ;;
esac
architectures=("$@")
(( ${#architectures[@]} )) || architectures=(x64 arm64)

command -v dotnet >/dev/null || { echo "error: dotnet is not installed" >&2; exit 1; }
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$PROJECT" | head -n1)
[[ -n $version ]] || { echo "error: no <Version> in $PROJECT" >&2; exit 1; }

mkdir -p "$DIST"
for arch in "${architectures[@]}"; do
    case "$arch" in
        x64|arm64) ;;
        *) echo "error: unknown architecture $arch (x64, arm64)" >&2; exit 1 ;;
    esac
    staging=$(mktemp -d)
    trap 'rm -rf "$staging"' EXIT
    dotnet publish "$PROJECT" -c Release -r "linux-$arch" --self-contained true -o "$staging/FlowRateBot" \
        -nologo -nodeReuse:false -p:UseSharedCompilation=false \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:DebugType=none
    rm -f "$staging/FlowRateBot/appsettings.Development.json"
    archive="$DIST/FlowRateBot-$version-linux-$arch.tar.gz"
    tar -C "$staging" -czf "$archive" FlowRateBot
    rm -rf "$staging"
    trap - EXIT
    echo "$archive"
done
