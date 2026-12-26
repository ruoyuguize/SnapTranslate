# Produce explicit NSIS file lists. Never include an entire development directory.
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
    $base=(Resolve-Path '..\offline').Path
    $parts=@(
        'translate.py',
        'python\python.exe','python\python311.dll','python\python311.zip','python\python311._pth',
        'python\LICENSE.txt','python\vcruntime140.dll','python\vcruntime140_1.dll',
        'python\_bz2.pyd','python\_lzma.pyd','python\_socket.pyd','python\select.pyd','python\unicodedata.pyd',
        'python\ctranslate2\_ext.cp311-win_amd64.pyd','python\ctranslate2\ctranslate2.dll',
        'python\ctranslate2\cudnn64_9.dll','python\ctranslate2\libiomp5md.dll',
        'python\sentencepiece\_sentencepiece.cp311-win_amd64.pyd',
        'python\sentencepiece\__init__.py','python\sentencepiece\_version.py'
    )
    foreach($model in 'en\translate-en_zh-1_9','zh\translate-zh_en-1_9'){
        foreach($part in 'metadata.json','README.md','sentencepiece.model','model\config.json','model\model.bin','model\shared_vocabulary.json'){
            $parts+="$model\$part"
        }
    }
    $install=@('!macro InstallModels')
    $remove=@('!macro RemoveModels')
    $directories=@()
    $lastDir=''
    foreach($part in ($parts+@('CTranslate2-LICENSE.txt','SentencePiece-LICENSE.txt')|Sort-Object)){
        $source=if($part.EndsWith('-LICENSE.txt')){$part}else{"..\offline\$part"}
        if(!(Test-Path -LiteralPath $source -PathType Leaf)){throw "Missing dependency: $source"}
        $dir=Split-Path "offline\$part" -Parent
        if($dir -ne $lastDir){
            $install+='  SetOutPath "$INSTDIR\'+$dir+'"'
            $lastDir=$dir
        }
        while($dir){
            $directories+=$dir
            $dir=Split-Path -Path $dir -Parent
        }
        $install+='  File "'+$source+'"'
        $remove+='  Delete "$INSTDIR\offline\'+$part+'"'
    }
    foreach($dir in ($directories|Sort-Object -Unique -Descending)){
        $remove+='  RMDir "$INSTDIR\'+$dir+'"'
    }
    $install+='!macroend'
    $remove+='!macroend'
    ($install+$remove)|Set-Content models.nsh -Encoding utf8
} finally {Pop-Location}
