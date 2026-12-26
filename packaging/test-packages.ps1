# Test real packages with no startup or shortcut opt-in and no existing installation.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$expected=Join-Path $root 'SnapTranslate.next.exe'
if(!(Test-Path -LiteralPath $expected)){$expected=Join-Path $root 'SnapTranslate.exe'}
$key='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SnapTranslate_7168'
$startup='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$backup=[Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run","SnapTranslate_7168",$null)
if(Test-Path -LiteralPath $key){throw 'An installation is already registered. No test was run.'}
if(Get-Process SnapTranslate -ErrorAction SilentlyContinue){throw 'Please exit SnapTranslate before running installer tests.'}
$id=[guid]::NewGuid().ToString('N').Substring(0,8)
$target=Join-Path $PSScriptRoot "测试目录 $id"
$exe=Join-Path $target 'SnapTranslate.exe'
$uninstaller=Join-Path $target 'Uninstall.exe'
$preferences=Join-Path $target 'preferences.txt'
$keep=Join-Path $target 'user-file.txt'
$dictionary=Join-Path $target 'ocr\data\user.traineddata'
$ocrFiles=@('ReadScreen.exe','tesseract50.dll','leptonica-1.82.0.dll','latin.tsv','NOTICE.txt','LICENSE.txt','Leptonica-license.txt','franc-license.txt')
$ocrFiles+=@('chi_sim','jpn','kor','Latin','rus','tha','vie') | ForEach-Object { "data\$_.traineddata" }
$full=Join-Path $root 'SnapTranslate-Setup.exe'
$lite=Join-Path $root 'SnapTranslate-Setup-Lite.exe'
function Start-SetupTest([string]$path,[string]$options) {
    $p=Start-Process -FilePath $path -ArgumentList $options -WindowStyle Hidden -PassThru
    if(!$p.WaitForExit(90000)){throw "Installer timed out: $path"}
    if($p.ExitCode -ne 0){throw "Installer returned $($p.ExitCode): $path"}
}
function Assert-Registration([int]$models) {
    $r=Get-ItemProperty -LiteralPath $key
    if($r.InstallLocation -ne $target -or $r.UninstallString -ne ('"'+$uninstaller+'"') -or $r.Models -ne $models){throw 'Incorrect uninstall registration'}
    if($r.StartMenu -or $r.Desktop){throw 'Silent install created a shortcut'}
    if(([Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run","SnapTranslate_7168",$null)) -ne $backup){throw 'Unexpected autostart change'}
    if(!(Test-Path -LiteralPath $uninstaller) -or !(Test-Path -LiteralPath $exe)){throw 'Missing application files'}
    if((Get-FileHash $exe).Hash -ne (Get-FileHash $expected).Hash){throw 'Application build differs'}
    if($r.DisplayVersion -ne '1.2.0'){throw 'Wrong application version'}
    foreach($file in $ocrFiles){
        if((Get-FileHash -LiteralPath "$target\ocr\$file").Hash -ne (Get-FileHash -LiteralPath "$root\ocr\$file").Hash){throw "OCR component differs: $file"}
    }
    $size=(Get-ChildItem -LiteralPath $target -File -Recurse|Measure-Object Length -Sum).Sum
    "$($r.DisplayName) $size bytes, reported $($r.EstimatedSize) KiB"
}
function Uninstall-TestCopy {
    if((Get-ItemPropertyValue -LiteralPath $key -Name InstallLocation) -ne $target){throw 'Refusing to uninstall a different copy'}
    Start-SetupTest $uninstaller '/S'
    for($n=0;$n -lt 150 -and ((Test-Path -LiteralPath $key) -or (Test-Path -LiteralPath $uninstaller));$n++){Start-Sleep -Milliseconds 100}
    if((Test-Path -LiteralPath $key) -or (Test-Path -LiteralPath $exe) -or (Test-Path -LiteralPath $uninstaller)){throw 'Uninstall incomplete'}
}
"Testing $target"
try{
    Start-SetupTest $lite "/S /D=$target"
    Assert-Registration 0
    '仅离线','off','ja','zh'|Set-Content -LiteralPath $preferences -Encoding utf8
    'preserve'|Set-Content -LiteralPath $keep
    'preserve'|Set-Content -LiteralPath $dictionary
    $proc=Start-Process -FilePath $exe -WindowStyle Hidden -PassThru
    Start-Sleep -Seconds 2
    $proc.Refresh()
    if($proc.HasExited){throw 'Lite launch failed'}
    "Lite launch RAM $([math]::Round($proc.WorkingSet64/1MB,1)) MiB"
    Start-SetupTest $full "/S /D=$target"
    Assert-Registration 1
    if(!$proc.HasExited){throw 'Update did not close the running instance'}
    if(((Get-Content $preferences) -join ',') -ne '仅离线,off,ja,zh'){throw 'Preference lost'}
    foreach($lang in 'en','zh'){
        $out=& "$root\measure-worker.ps1" (Join-Path $target 'offline') $lang
        $out
        if($out.Count -lt 3 -or ($out -join ' ') -match 'Error|Traceback'){throw 'Worker failure'}
    }
    Start-SetupTest $lite "/S /D=$target"
    Assert-Registration 0
    if(Test-Path "$target\offline"){throw 'Models left after switch to Lite'}
    Uninstall-TestCopy
    if((Get-Content $keep) -ne 'preserve'){throw 'Unrelated file deleted'}
    if((Get-Content -LiteralPath $dictionary) -ne 'preserve'){throw 'User dictionary deleted'}
    Remove-Item -LiteralPath $dictionary
    [IO.Directory]::Delete("$target\ocr\data",$false)
    [IO.Directory]::Delete("$target\ocr",$false)
    if((Get-ChildItem -LiteralPath $target -Force|Measure-Object).Count -ne 1){throw 'Installer left files behind'}
    $p=Start-Process $lite -ArgumentList "/S /D=$target" -WindowStyle Hidden -Wait -PassThru
    if($p.ExitCode -eq 0 -or (Test-Path $exe)){throw 'Nonempty target was accepted'}
    Remove-Item -LiteralPath $keep
    Start-SetupTest $full "/S /D=$target"
    Assert-Registration 1
    Uninstall-TestCopy
    if((Test-Path $target) -and (Get-ChildItem $target -Force)){throw 'Full uninstall left files behind'}
    'PASS: Full and Lite install, multilingual OCR, running upgrade, downgrade, language preferences, offline worker, uninstall, user dictionary and folder safety.'
}finally{
    if((Test-Path $key) -and (Test-Path $uninstaller) -and (Get-ItemPropertyValue $key InstallLocation) -eq $target){Uninstall-TestCopy}
}
