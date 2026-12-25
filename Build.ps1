[CmdletBinding()]
param([switch]$TestServer, [switch]$RebuildArt)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath("$PSScriptRoot\..\..")
$null = New-Item -ItemType Directory -Force -Path "$root\logs"
$api = "$root\references\VisitAPI"
$out = "$root\artifacts\TarkovLoaner-0.3.0"
$mods = "$out\SPT_Runtime\user\mods"
$server = "$mods\TarkovLoaner"
$pack = "$mods\VisitAPI-Server\packs\TarkovLoaner"
$client = "$out\BepInEx\plugins\TarkovLoaner"
$runtime = "$root\sandbox\SPT_Runtime"
$database = "$runtime\SPT_Data\database"
$art = "$root\artifacts\LoanerArt"
$coin = "mods/tarkovloaner/sigil_coin.bundle"
if ((git -C $api rev-parse HEAD) -ne '8681f4dab6e9390b7bd8d0a2b75c2ebe9a2a0fd0') { throw 'Expected VisitAPI 1.4.0 source (8681f4d).' }
if ($RebuildArt -or !(Test-Path "$art\$coin") -or !(Test-Path "$art\loaner_patch.bundle")) {
    & "$PSScriptRoot\Build-Art.ps1"
}
function Invoke-LoanBuild([string]$Project) {
    dotnet build $Project -c Release -p:SkipDeploy=true -p:NuGetAudit=false -p:Platform=x64
    if ($LASTEXITCODE) { throw "Build failed for $Project" }
}
Invoke-LoanBuild "$api\Compiler"
foreach ($project in 'Server','Client','Tests') { Invoke-LoanBuild "$PSScriptRoot\$project" }
dotnet "$PSScriptRoot\Tests\bin\x64\Release\net10.0\Tests.dll"
if ($LASTEXITCODE) { throw 'Loan tests failed.' }
foreach ($dir in $server,$client,$pack,"$pack\spawns","$server\bundles\mods\tarkovloaner") {
    $null = New-Item -Path $dir -ItemType Directory -Force
}
Copy-Item -LiteralPath "$PSScriptRoot\Server\bin\x64\Release\net10.0\TarkovLoaner.dll" -Destination $server -Force
Copy-Item -LiteralPath "$PSScriptRoot\Client\bin\x64\Release\net10.0\TarkovLoaner.Client.dll" -Destination $client -Force
Copy-Item -LiteralPath "$PSScriptRoot\docs\PLAYING.md" -Destination "$server\README.md" -Force
Copy-Item -LiteralPath "$PSScriptRoot\Artwork\kassa.png","$PSScriptRoot\Server\bundles.json" -Destination $server -Force
Copy-Item -LiteralPath "$art\$coin" -Destination "$server\bundles\$coin" -Force
Copy-Item -LiteralPath "$art\loaner_patch.bundle" -Destination $client -Force
Copy-Item -Path "$PSScriptRoot\Pack\*" -Destination $pack -Recurse -Force
$scriptFile = Get-ChildItem -Path "$pack\scripts\*.dlg"
dotnet "$api\Compiler\bin\x64\Release\net10.0\dlgc.dll" $scriptFile.FullName --native en --lang en -o $pack
if ($LASTEXITCODE) { throw 'VisitAPI dialogue compilation failed.' }
$media = Get-Content -LiteralPath "$pack\media\$($scriptFile.BaseName).json" -Raw | ConvertFrom-Json -AsHashtable
if ($media.Count -lt 2 -or ($media.Values | Where-Object image -ne 'kassa-office.png') -or
    !(Select-String -LiteralPath "$pack\screens\$($scriptFile.BaseName).json" -SimpleMatch '"Services"' -Quiet)) {
    throw 'Missing office art on a Kassa dialogue node.'
}

$events = foreach ($map in 'bigmap','factory4_day','factory4_night','interchange','laboratory','lighthouse','rezervbase','sandbox','sandbox_high','shoreline','tarkovstreets','woods','labyrinth','terminal','laboratory_dark','laboratory_event','factory_event') {
    $location = Get-Content -Raw -LiteralPath "$database\locations\$map\base.json" | ConvertFrom-Json -AsHashtable
    if (!$location.Id) { throw "Missing location id for $map" }
    $key = $location.Id.ToLowerInvariant()
    foreach ($count in 1..4) {
        $small = $key -match 'factory|labyrinth|laboratory'
        @{
            id = "loaner-$key-$count"
            map = $key
            role = 'blackDivision'
            difficulty = 'impossible'
            on = 'event'
            attack = $true
            leash = 85
            hold = $false
            min = $count
            max = $count
            radius = 6
            distance = if ($small) { @{min=28;max=65} } else { @{min=75;max=145} }
        }
    }
}
if (($events.id | Sort-Object -Unique).Count -ne $events.Count) { throw 'Duplicate collector event id' }
$events | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath "$pack\spawns\collectors.json" -Encoding utf8NoBOM

# Tint the original four tallies and broken rings in the HUD at runtime.
Add-Type -AssemblyName System.Drawing
$icon = [Drawing.Bitmap]::new(512,512)
$graphics = [Drawing.Graphics]::FromImage($icon)
$gold = [Drawing.Pen]::new([Drawing.Color]::White,16)
try {
    $graphics.SmoothingMode = 'AntiAlias'
    $graphics.Clear([Drawing.Color]::Transparent)
    $graphics.DrawArc($gold,76,76,360,360,49,352)
    $gold.Width = 4
    $graphics.DrawArc($gold,98,98,316,316,49,352)
    $gold.Width = 22
    foreach ($x in 175,222,269,316) { $graphics.DrawLine($gold,$x,338,($x+22),174) }
    $graphics.DrawLine($gold,138,291,374,221)
    $icon.Save("$client\hunt.png",[Drawing.Imaging.ImageFormat]::Png)
} finally {
    $gold.Dispose()
    $graphics.Dispose()
    $icon.Dispose()
}
Compress-Archive -Path "$out\*" -DestinationPath "$out.zip" -Force
dotnet build "$api\Server" -c Release -p:Platform=x64 -p:ImplicitUsings=disable -p:SkipDeploy=true -p:NuGetAudit=false -p:RestoreConfigFile="$PSScriptRoot\NuGet.Config"
if ($LASTEXITCODE) { throw 'VisitAPI server build failed.' }
dotnet build "$api\Client" -c Release -p:Platform=x64 -p:GameDir="$root\client-test" -p:SkipDeploy=true -p:NuGetAudit=false
if ($LASTEXITCODE) { throw 'VisitAPI client build failed.' }
$bundle = "$out-WithVisitAPI"
$apiClient = "$bundle\BepInEx\plugins\VisitAPI"
$apiServer = "$bundle\SPT_Runtime\user\mods\VisitAPI-Server"
$null = New-Item -Path $apiClient,$apiServer -ItemType Directory -Force
Copy-Item -Path "$out\*" -Destination $bundle -Recurse -Force
Copy-Item -LiteralPath "$api\Client\bin\x64\Release\VisitAPI.Client.dll" -Destination $apiClient -Force
Copy-Item -LiteralPath "$api\Server\bin\x64\Release\net10.0\VisitAPI-Server.dll" -Destination $apiServer -Force
Copy-Item -LiteralPath "$api\LICENSE" -Destination "$apiServer\VisitAPI-LICENSE.txt" -Force
Compress-Archive -Path "$bundle\*" -DestinationPath "$bundle.zip" -Force
if ($TestServer) {
    if (Test-Path "$runtime\user\profiles\*.json") { throw 'Expected the empty sandbox.' }
    Copy-Item -Path "$mods\*" -Destination "$runtime\user\mods" -Recurse -Force
    Copy-Item -LiteralPath "$api\Server\bin\x64\Release\net10.0\VisitAPI-Server.dll" -Destination "$runtime\user\mods\VisitAPI-Server" -Force
    & "$PSScriptRoot\Test-Sandbox.ps1"
}
