param([switch]$LiteOnly,[switch]$FullOnly)
$ErrorActionPreference='Stop'
if($LiteOnly -and $FullOnly){throw 'Choose one edition or omit both switches.'}
Push-Location $PSScriptRoot
try {
    $compiler="$PSScriptRoot\nsis-3.11\Bin\makensis.exe"
    if(!(Test-Path -LiteralPath $compiler)){
        $hash='C7D27F780DDB6CFFB4730138CD1591E841F4B7EDB155856901CDF5F214394FA1'
        if(!(Test-Path nsis.zip)){Invoke-WebRequest 'https://downloads.sourceforge.net/project/nsis/NSIS%203/3.11/nsis-3.11.zip' -OutFile nsis.zip}
        if((Get-FileHash nsis.zip).Hash -ne $hash){throw 'NSIS archive checksum failed'}
        tar.exe -xf nsis.zip
    }
    Push-Location ..
    try { & .\build.ps1 -Stage } finally { Pop-Location }
    if($LASTEXITCODE){throw 'Build failed'}
    if(!$LiteOnly){& .\stage.ps1}
    if(!$FullOnly){
        & $compiler /INPUTCHARSET UTF8 /V2 /DLITE setup.nsi
        if($LASTEXITCODE){throw 'Lite installer failed'}
    }
    if(!$LiteOnly){
        & $compiler /INPUTCHARSET UTF8 /V2 setup.nsi
        if($LASTEXITCODE){throw 'Full installer failed'}
    }
    Get-Item ..\SnapTranslate-Setup*.exe | Select-Object Name,Length
}finally{Pop-Location}
