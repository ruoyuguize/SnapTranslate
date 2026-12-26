Add-Type -AssemblyName System.Drawing
function Test-Script($text,$font,$model='Latin+jpn+kor+rus+chi_sim+tha'){
    $f=[Drawing.Font]::new($font,34,[Drawing.GraphicsUnit]::Pixel)
    $bmp=[Drawing.Bitmap]::new(940,90)
    $g=[Drawing.Graphics]::FromImage($bmp)
    $g.Clear([Drawing.Color]::White)
    $g.DrawString($text,$f,[Drawing.Brushes]::Black,10,18)
    $img=[byte[]]::new($bmp.Width*$bmp.Height)
    for($i=0;$i -lt $img.Length;$i++){$img[$i]=$bmp.GetPixel($i%940,[Math]::Floor($i/940)).R}
    $si=[Diagnostics.ProcessStartInfo]::new("$PWD\ocr\ReadScreen.exe",$model)
    $si.RedirectStandardOutput=$si.RedirectStandardInput=$si.RedirectStandardError=$si.CreateNoWindow=$true
    $si.StandardOutputEncoding=[Text.Encoding]::UTF8
    $si.UseShellExecute=$false
    $sw=[Diagnostics.Stopwatch]::StartNew()
    $p=[Diagnostics.Process]::Start($si)
    $wr=[IO.BinaryWriter]::new($p.StandardInput.BaseStream)
    $wr.Write([int]940);$wr.Write([int]90);$wr.Write($img);$wr.Dispose()
    $out=$p.StandardOutput.ReadToEnd()
    $p.StandardError.ReadToEnd()
    $p.WaitForExit()
    "$($p.ExitCode) $($sw.ElapsedMilliseconds)ms  $text >>> "+((($out -split "\n") | Where-Object { $_ -match '^5\s' }|ForEach-Object { ($_ -split "\t")[11]}) -join ' ')
    $g.Dispose();$bmp.Dispose();$f.Dispose()
}
Test-Script '明日は良い天気です。' 'Yu Gothic UI'
Test-Script '안녕하세요 만나서 반갑습니다' 'Malgun Gothic'
Test-Script 'Bonjour, comment allez-vous ?' 'Arial'
Test-Script 'Please close the window.' 'Arial'
Test-Script '欢迎使用截图翻译' 'Microsoft YaHei UI'
Test-Script 'Привет, как дела?' 'Arial'
Test-Script 'สวัสดีชาวโลก' 'Tahoma'
