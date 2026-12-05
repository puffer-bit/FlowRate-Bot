<#
.SYNOPSIS
Builds the bot and starts it from Bot/Bot.Worker, as the IDE does.
.DESCRIPTION
The settings come from appsettings.json of Bot.Worker; the login code from user secrets
(dotnet user-secrets set Bot:LoginCode <code> in Bot/Bot.Worker).
.PARAMETER Configuration
Debug (the default) or Release.
.PARAMETER Arguments
Anything else goes to the bot, such as settings: --Server:Host=example.org
.EXAMPLE
powershell -ExecutionPolicy Bypass -File run.ps1
powershell -ExecutionPolicy Bypass -File run.ps1 -Configuration Release
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Debug",
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Arguments = @()
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

Set-Location (Resolve-Path (Join-Path $PSScriptRoot "..\.."))

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw "The .NET SDK (dotnet) is not installed" }
$ErrorActionPreference = "Continue"
dotnet build Bot/Bot.Worker -c $Configuration -nologo -v quiet -nodeReuse:false -p:UseSharedCompilation=false
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Set-Location Bot/Bot.Worker
dotnet run -c $Configuration --no-build -- @Arguments
exit $LASTEXITCODE
