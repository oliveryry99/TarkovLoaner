$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath("$PSScriptRoot\..\..")
$runtime = "$root\sandbox\SPT_Runtime"
$exe = "$runtime\SPT.Server.exe"
$target = "$runtime\user\mods\TarkovLoaner\TarkovLoaner.dll"
$http = Get-Content -Raw -LiteralPath "$runtime\SPT_Data\configs\http.json" | ConvertFrom-Json
$port = $http.port
if ($http.ip -ne '127.0.0.1' -or $port -notin 18650,18651 -or (Test-Path "$runtime\user\profiles\*.json")) {
    throw 'Expected an empty loopback sandbox on port 18650 or 18651.'
}
if (Get-Process -Name SPT.Server -ErrorAction SilentlyContinue | Where-Object Path -eq $exe) { throw 'Sandbox in use' }
dotnet build "$PSScriptRoot\Server" -c Sandbox -p:SandboxCheck=true -p:NuGetAudit=false -p:Platform=x64
if ($LASTEXITCODE) { throw 'Sandbox fixture build failed' }
Copy-Item -LiteralPath "$PSScriptRoot\Server\bin\x64\Sandbox\net10.0\TarkovLoaner.dll" -Destination $target -Force
$log = "$root\logs\Loaner-$(Get-Date -Format yyyyMMdd-HHmmss)"
Write-Output $log
$process = $null
try {
    $process = Start-Process -FilePath $exe -WorkingDirectory $runtime -WindowStyle Hidden -PassThru -RedirectStandardOutput "$log.out" -RedirectStandardError "$log.err"
    $deadline = (Get-Date).AddSeconds(80)
    while (!(Select-String -LiteralPath "$log.out" -Pattern 'Started websocket at' -Quiet)) {
        if ($process.HasExited -or (Get-Date) -gt $deadline -or (Select-String -LiteralPath "$log.out" -Pattern 'Hosting failed|Unhandled exception|Exception:|Critical error' -Quiet)) {
            Get-Content -LiteralPath "$log.out","$log.err" -Tail 24
            throw "Check $log"
        }
        Start-Sleep -Milliseconds 500
    }
    if (!(Get-NetTCPConnection -State Listen -LocalPort $port -OwningProcess $process.Id -ErrorAction SilentlyContinue)) { throw 'Sandbox did not bind' }
    function Read-LoanRoute([string]$path) {
        $reply = Invoke-WebRequest -Uri "https://127.0.0.1:$port/$path" -Headers @{responsecompressed='0'} -SkipCertificateCheck -TimeoutSec 10 -MaximumRedirection 0
        return ([Text.Encoding]::UTF8.GetString($reply.RawContentStream.ToArray()) | ConvertFrom-Json -AsHashtable)
    }
    $events = (Read-LoanRoute 'visitapi/spawns').data | Where-Object id -Like 'loaner-*'
    $assets = @{
        'files/trader/avatar/6b40aab70c57ea0000000001-kassa.png' = 'TarkovLoaner\kassa.png'
        'files/quest/icon/TarkovLoaner/third-copy.png' = 'VisitAPI-Server\packs\TarkovLoaner\images\banners\third-copy.png'
        'files/dialogue/event/TarkovLoaner/kassa-office.png' = 'VisitAPI-Server\packs\TarkovLoaner\images\dialogue\kassa-office.png'
    }
    foreach ($url in $assets.Keys) {
        $image = Invoke-WebRequest -Uri "https://127.0.0.1:$port/$url" -SkipCertificateCheck -TimeoutSec 10
        $image.RawContentStream.Position = 0
        $expected = Get-FileHash -LiteralPath "$runtime\user\mods\$($assets[$url])"
        if ((Get-FileHash -InputStream $image.RawContentStream).Hash -ne $expected.Hash) { throw "Incorrect image at $url" }
    }
    Write-Output 'Verified portrait, quest banner and office image bytes over HTTPS.'
    $catalog = Invoke-WebRequest -Uri "https://127.0.0.1:$port/singleplayer/bundles" -Headers @{responsecompressed='0'} -SkipCertificateCheck -TimeoutSec 10
    if (![Text.Encoding]::UTF8.GetString($catalog.RawContentStream.ToArray()).Contains('mods/tarkovloaner/sigil_coin.bundle')) {
        throw 'The client bundle catalog is missing the Sigil Coin.'
    }
    Write-Output 'Verified Sigil Coin registration in the client bundle catalog.'
    if ($events.Count -ne 68 -or (Read-LoanRoute 'loaner/dispatch').data.count -ne 0 -or
        (Read-LoanRoute 'loaner/debug/dispatch').data.count -ne 0) { throw 'Unexpected spawn or idle dispatch response' }
    if ((Read-LoanRoute 'launcher/v2/profiles').Response.Count -ne 0) { throw 'Fixture left a profile' }
    Select-String -LiteralPath "$log.out" -Pattern 'Loan sandbox|Collector .*weapon' | ForEach-Object Line
    if (!(Select-String -LiteralPath "$log.out" -Pattern 'Loan sandbox: one-shot debug hunt' -Quiet)) { throw "Missing fixture results in $log" }
    Write-Output 'Verified live VisitAPI events, idle dispatch and empty profiles.'
} finally {
    if ($null -ne $process) {
        if (!$process.HasExited -and $process.Path -eq $exe) {
            $process.Kill()
            if (!$process.WaitForExit(15000)) { throw 'Sandbox has not stopped' }
        }
        $process.Dispose()
    }
    Copy-Item -LiteralPath "$PSScriptRoot\Server\bin\x64\Release\net10.0\TarkovLoaner.dll" -Destination $target -Force
}
