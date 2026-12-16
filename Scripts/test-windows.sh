#!/usr/bin/env bash
set -euo pipefail
cd -- "$(dirname -- "$0")/.."

usage() {
    echo 'Usage: Scripts/test-windows.sh [--local | --ci]'
    echo 'Default: use Windows interop with .NET 10+, otherwise dispatch Windows CI on the pushed branch.'
}
if (( $# > 1 )); then usage >&2; exit 2; fi
case "${1-}" in
    --help|-h) usage; exit 0 ;;
    --local|--ci|'') ;;
    *) usage >&2; exit 2 ;;
esac

if [[ ${1-} != --ci ]]; then
    if command -v wslpath >/dev/null && command -v powershell.exe >/dev/null &&
        timeout 20s powershell.exe -NoProfile -NonInteractive -Command '
            if (![Environment]::UserInteractive) { exit 1 }
            if ((Get-ExecutionPolicy) -in "Restricted","AllSigned") { exit 1 }
            if (!(Get-Command dotnet.exe -ErrorAction SilentlyContinue)) { exit 1 }
            if (!(dotnet.exe --list-sdks | Where-Object { $_ -match "^(1[0-9]|[2-9][0-9])\." })) { exit 1 }
        ' >/dev/null 2>&1; then
        echo 'Running Dayweft and its synthetic helper on your Windows desktop. These windows will take focus.'
        script=$(wslpath -w "$PWD/Scripts/test-windows-local.ps1")
        root=$(wslpath -w "$PWD")
        exec powershell.exe -NoProfile -NonInteractive -File "$script" -Repo "$root"
    fi
    echo 'Local mode needs Windows PowerShell interop, permission to run scripts, an interactive desktop and a Windows .NET 10+ SDK.' >&2
    if [[ ${1-} == --local ]]; then exit 1; fi
fi

echo 'Running the published Windows app on a GitHub-hosted Windows runner.'
export TMPDIR="$PWD/.build" XDG_CACHE_HOME="$PWD/.build/cache"
mkdir -p "$XDG_CACHE_HOME"
branch=$(git symbolic-ref --short -q HEAD) || { echo 'CI needs a checked-out branch.' >&2; exit 1; }
sha=$(git rev-parse HEAD)
if [[ -n $(git status --porcelain) ]]; then
    echo 'Warning: CI tests the pushed commit. Uncommitted edits are excluded.' >&2
fi
repo=$(gh repo view --json nameWithOwner --jq .nameWithOwner)
remote=$(gh api "repos/$repo/git/ref/heads/$branch" --jq .object.sha)
if [[ "$sha" != "$remote" ]]; then
    echo "Local HEAD differs from $repo/$branch. Nothing dispatched." >&2
    exit 1
fi
token=$(cat /proc/sys/kernel/random/uuid)
echo "Dispatching $repo $branch at $sha (test $token)"
gh workflow run windows.yml -R "$repo" --ref "$branch" -f "test_id=$token"
for attempt in {1..30}; do
    run=$(gh run list -R "$repo" --workflow windows.yml --event workflow_dispatch --branch "$branch" \
        --commit "$sha" --json databaseId,displayTitle --jq ".[] | select(.displayTitle == \"Windows $token\") | .databaseId") || run=''
    if [[ "$run" =~ ^[0-9]+$ ]]; then break; fi
    sleep 4
done
if [[ ! "$run" =~ ^[0-9]+$ ]]; then
    echo "No matching run found for $token on $sha. Check the workflow before retrying." >&2
    exit 1
fi
echo "https://github.com/$repo/actions/runs/$run"
if ! gh run watch "$run" -R "$repo" --interval 10 --exit-status; then
    gh run view "$run" -R "$repo" --log-failed >&2 || true
    exit 1
fi
echo "Windows desktop tests passed on $sha."
