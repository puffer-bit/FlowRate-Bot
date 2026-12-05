#!/usr/bin/env bash
# Builds the whole solution, tests included. The Docker image is made by docker compose (see
# docker-compose.yml at the root).
#
# Usage: ./build.sh                   Debug build
#        ./build.sh -c Release        another configuration
#        ./build.sh --no-restore      anything else goes to dotnet build as is
#
# No MSBuild node and no compiler server outlives the build.
set -euo pipefail

script=$(readlink -f "$0")
cd "$(dirname "$script")/../.."

configuration=Debug
arguments=()
while (( $# )); do
    case "$1" in
        -c|--configuration) configuration=${2:-}; shift ;;
        -h|--help) sed -n '2,9p' "$script"; exit 0 ;;
        *) arguments+=("$1") ;;
    esac
    shift
done

command -v dotnet >/dev/null || { echo "error: dotnet is not installed" >&2; exit 1; }
dotnet build FlowRateBot.sln -c "$configuration" -nologo -nodeReuse:false -p:UseSharedCompilation=false ${arguments[@]+"${arguments[@]}"}
