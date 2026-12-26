# Remove the optional word dictionaries for Latin and Russian. Keep the
# recognition networks, label maps, punctuation and character tables.
param([string]$Folder="$PSScriptRoot\..\ocr\data")
foreach($lang in 'Latin','rus'){
    $path=Join-Path $Folder "$lang.traineddata"
    $data=[IO.File]::ReadAllBytes($path)
    if([BitConverter]::ToInt32($data,0) -ne 24){throw 'Unexpected traineddata layout'}
    $offset=[BitConverter]::ToInt64($data,4+8*19)
    if($offset -le 0){continue}
    $tail=[BitConverter]::ToInt64($data,4+8*20)
    if($tail -lt $offset -or $tail -ge $data.Length){throw 'Invalid component offset'}
    $size=$tail-$offset
    for($i=19;$i -lt 24;$i++){
        $value=if($i -eq 19){-1}else{[BitConverter]::ToInt64($data,4+8*$i)-$size}
        [BitConverter]::GetBytes([long]$value).CopyTo($data,4+8*$i)
    }
    [Array]::Copy($data,$tail,$data,$offset,($data.Length-$tail))
    $out=[IO.File]::Open($path,[IO.FileMode]::Create)
    try{$out.Write($data,0,($data.Length-$size))}finally{$out.Dispose()}
}
