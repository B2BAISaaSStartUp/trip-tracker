<#
  Runs one of the bash scripts in a small Linux container on the Compose network, so it needs only Docker.
  Use this on Windows: Git Bash can hang between commands. The container reaches the API as http://api:5183.

    cd deploy/local
    ./scripts/run.ps1 smoke
    ./scripts/run.ps1 seed
    ./scripts/run.ps1 live-checks -Repeats 30
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('smoke', 'seed', 'live-checks')]
    [string] $Script,

    [int] $Repeats = 25
)

$work = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

docker run --rm `
    --network trip-tracker_default `
    -v "${work}:/work" -w /work `
    -e BASE_URL=http://api:5183 `
    -e REPEATS=$Repeats `
    alpine:3.20 `
    sh -c "apk add --no-cache bash curl > /dev/null && bash scripts/$Script.sh"

exit $LASTEXITCODE
