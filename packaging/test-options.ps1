# Exercise shortcut and startup branches with private destinations, never the live Run key.
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
    $id=[guid]::NewGuid().ToString('N').Substring(0,8)
    $key="Software\SnapTranslateSetupCheck-$id"
    $dir=Join-Path $PSScriptRoot "选项验证 $id"
    $desk="$dir\desktop.lnk"; $start="$dir\menu.lnk"
    $nsi=Get-Content setup.nsi -Raw
    if(!(Test-Path '..\SnapTranslate.next.exe')){
        $nsi=$nsi.Replace('..\SnapTranslate.next.exe','..\SnapTranslate.exe')
    }
    $nsi=$nsi.Replace('Software\Microsoft\Windows\CurrentVersion\Uninstall\SnapTranslate_7168',"$key\entry").Replace('Software\Microsoft\Windows\CurrentVersion\Run',"$key\launch")
    $nsi=$nsi.Replace('$DESKTOP\截图翻译.lnk','$INSTDIR\desktop.lnk').Replace('$SMPROGRAMS\截图翻译.lnk','$INSTDIR\menu.lnk')
    $nsi=$nsi.Replace('..\SnapTranslate-Setup-Lite.exe',"verify-$id.exe")
    if ($nsi.Contains('CurrentVersion\Run') -or $nsi.Contains('$DESKTOP\') -or $nsi.Contains('$SMPROGRAMS\') -or !$nsi.Contains("$key\entry")){throw 'Unexpected test configuration'}
    function Invoke-SettingsInstall([int]$Desktop,[int]$Menu,[int]$Startup){
        $marker='Function ShowOptions'
        $override="    StrCpy £Desk $Desktop§n    StrCpy £MenuLink $Menu§n    StrCpy £Startup $Startup§n".Replace('£','$').Replace('§n',[Environment]::NewLine)
        $offset=$nsi.LastIndexOf('FunctionEnd',$nsi.IndexOf($marker))
        $nsi.Insert($offset,$override)|Set-Content "verify-$id.nsi" -Encoding utf8
        & .\nsis-3.11\Bin\makensis.exe /INPUTCHARSET UTF8 /V2 /DLITE "verify-$id.nsi"
        if($LASTEXITCODE){throw 'Test installer build failed'}
        $p=Start-Process "$PSScriptRoot\verify-$id.exe" -ArgumentList "/S /D=$dir" -Wait -PassThru -WindowStyle Hidden
        if($p.ExitCode -ne 0){throw "Installer failed: $($p.ExitCode)"}
        if(([int](Test-Path $desk)) -ne $Desktop -or ([int](Test-Path $start)) -ne $Menu){throw 'Shortcut options failed'}
        $value=[Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\$key\launch","SnapTranslate_7168",$null)
        if(($Startup -and $value -ne ('"'+$dir+'\SnapTranslate.exe"')) -or (!$Startup -and $value)){throw "Autostart mismatch: $value"}
        "OK desktop=$Desktop menu=$Menu startup=$Startup"
    }
    Invoke-SettingsInstall 1 0 1
    Invoke-SettingsInstall 0 1 0
    Invoke-SettingsInstall 1 1 1
    $shell=New-Object -ComObject WScript.Shell
    $link=$shell.CreateShortcut($desk)
    if($link.TargetPath -ne "$dir\SnapTranslate.exe"){throw 'Unexpected shortcut target'}
    $link.TargetPath="$env:WINDIR\notepad.exe"
    $link.Save()
    $p=Start-Process "$dir\Uninstall.exe" -ArgumentList '/S' -Wait -WindowStyle Hidden -PassThru
    Start-Sleep -Milliseconds 900
    if((Test-Path $start) -or !(Test-Path $desk) -or (Test-Path "HKCU:\$key\entry") -or ([Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\$key\launch","SnapTranslate_7168",$null))){throw "Uninstall mismatch: $dir $key"}
    Remove-Item -LiteralPath $desk
    [IO.Directory]::Delete($dir,$false)
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey("$key\launch",$false)
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($key,$false)
    Remove-Item -LiteralPath "verify-$id.exe","verify-$id.nsi"
    'PASS: redirect test registry and link cleanup, including a shortcut modified after installation'
}finally{Pop-Location}
