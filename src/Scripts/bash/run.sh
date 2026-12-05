#!/usr/bin/env bash
# Builds the bot and starts it from Bot/Bot.Worker, as the IDE does. The settings come from its appsettings.json;
# the login code from user secrets (dotnet user-secrets set Bot:LoginCode <code> in Bot/Bot.Worker).
#
# Usage: ./run.sh                     Debug build
#        ./run.sh -c Release          another configuration
#        ./run.sh -- --Server:Host=x  everything after -- goes to the bot, such as settings
set -euo pipefail

script=$(readlink -f "$0")
cd "$(dirname "$script")/../.."

PROJECT=Bot/Bot.Worker

configuration=Debug
while (( $# )); do
    case "$1" in
        -c|--configuration) configuration=${2:-}; shift ;;
        -h|--help) sed -n '2,7p' "$script"; exit 0 ;;
        --) shift; break ;;
        *) echo "Unknown option: $1" >&2; exit 1 ;;
    esac
    shift
done

command -v dotnet >/dev/null || { echo "error: dotnet is not installed" >&2; exit 1; }
dotnet build "$PROJECT" -c "$configuration" -nologo -v quiet -nodeReuse:false -p:UseSharedCompilation=false
cd "$PROJECT"
exec dotnet run -c "$configuration" --no-build -- "$@"
