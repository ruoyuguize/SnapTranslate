# Copy only the versioned runtime manifest from a 1.2.0 installation.
# Never import settings, user dictionaries or generated executables.
[CmdletBinding()]
param(
    [string]$From,
    [switch]$LiteOnly
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot\..").Path
if(!$From){
    $key='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SnapTranslate_7168'
    if(Test-Path -LiteralPath $key){$From=Get-ItemPropertyValue -LiteralPath $key -Name InstallLocation}
}
if(!$From -or !(Test-Path -LiteralPath $From -PathType Container)){
    throw 'Install SnapTranslate 1.2.0, or specify -From with an extracted installation path.'
}
$From=(Resolve-Path -LiteralPath $From).Path
$files=foreach($row in (Get-Content -LiteralPath "$PSScriptRoot\runtime.sha256" -Encoding UTF8)){
    if($row -notmatch '^([0-9a-f]{64})  ((?:ocr|offline)/[a-zA-Z0-9_./-]+)$' -or $row.Contains('..')){throw 'Invalid runtime manifest'}
    $hash=$Matches[1]; $path=$Matches[2]
    if($LiteOnly -and $path.StartsWith('offline/')){continue}
    $src=Join-Path $From $path
    $dst=Join-Path $root $path
    if(!(Test-Path -LiteralPath $src -PathType Leaf)){throw "Missing $path. Use the full edition, or pass -LiteOnly."}
    if((Get-FileHash -LiteralPath $src -Algorithm SHA256).Hash -ne $hash){throw "Unexpected version: $path"}
    if(Test-Path -LiteralPath $dst){
        if((Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash -ne $hash){throw "Refusing to overwrite $dst"}
        continue
    }
    [Tuple]::Create($src,$dst)
}
foreach($file in $files){
    [void][IO.Directory]::CreateDirectory((Split-Path $file.Item2 -Parent))
    [IO.File]::Copy($file.Item1,$file.Item2,$false)
}
Write-Host "Runtime files verified. Copied $(@($files).Count) files."
