# Builds the Windows setup into Output\.
#
#   .\package.ps1                   the architecture of the computer running it
#   .\package.ps1 -Arch arm64       amd64 | arm64
#   .\package.ps1 -PublishOnly      only publish the .NET projects into publish\ (CI builds
#                                   the web UI and setup in their own steps)
#
# Needs .NET, pnpm and Inno Setup (iscc on PATH). Mac/Linux: see package.sh.
param(
    [ValidateSet('amd64', 'arm64')]
    [string]$Arch = $(if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'amd64' }),
    [switch]$PublishOnly
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Invoke-Native([string]$Command) {
    # Judge native tools by exit code: Windows PowerShell turns their stderr into errors.
    $ErrorActionPreference = 'Continue'
    & ([scriptblock]::Create($Command))
    if ($LASTEXITCODE) { throw "$Command failed ($LASTEXITCODE)" }
}

$rid = @{ amd64 = 'win-x64'; arm64 = 'win-arm64' }[$Arch]
$projects = [ordered]@{
    'FUNC'         = 'publish'
    'FUNC.Tray'    = 'publish'
    'NodeService'  = 'publish\Services'
    'RetiService'  = 'publish\Services'
    'ValarService' = 'publish\Services'
}

Remove-Item publish -Force -Recurse -ErrorAction Ignore
foreach ($project in $projects.Keys) {
    Invoke-Native "dotnet publish $project -o $($projects[$project]) -r $rid"
}
if ($PublishOnly) { return }

Push-Location webui
try {
    Invoke-Native 'pnpm install'
    Invoke-Native 'pnpm build' # builds into publish\wwwroot
}
finally { Pop-Location }

$version = (Get-Content webui\package.json -Raw | ConvertFrom-Json).version
$arm = if ($Arch -eq 'arm64') { '/DMyArchitecture=arm64' } else { '' }
Remove-Item Output -Force -Recurse -ErrorAction Ignore
Invoke-Native "iscc packaging\windows\FUNC.iss /DMyAppVersion=$version $arm"
