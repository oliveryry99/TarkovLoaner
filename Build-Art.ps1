$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath("$PSScriptRoot\..\..")
$editor = $env:LOANER_UNITY_EDITOR ?? 'D:\SPT5\6000.5.7f1\Editor\Unity.exe'
$null = New-Item -ItemType Directory -Force -Path "$root\logs"
$log = "$root\logs\loaner-art.log"
if (!(Select-String -LiteralPath "$root\Art\ProjectSettings\ProjectVersion.txt" -SimpleMatch '6000.5.7f1 (017862109af0)' -Quiet)) {
    throw 'Expected Unity 6000.5.7f1'
}
Copy-Item -LiteralPath "$PSScriptRoot\Artwork\LoanerArt.cs" -Destination "$root\Art\Assets\Editor\LoanerArt.cs" -Force
$arguments = '-batchmode -quit -projectPath "{0}\Art" -executeMethod LoanerArt.Run -logFile "{1}"' -f $root,$log
$process = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -PassThru
$process.WaitForExit()
if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'Loaner models reloaded and rendered' -Quiet)) {
    Get-Content -LiteralPath $log -Tail 35
    throw "Unity build failed. See $log"
}
Write-Output 'Loaner models reloaded and rendered'
