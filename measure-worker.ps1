param([string]$Folder='offline',[string]$Source='en')
$info=[Diagnostics.ProcessStartInfo]::new()
$info.WorkingDirectory=(Resolve-Path $Folder).Path
$info.FileName=Join-Path $info.WorkingDirectory 'python\python.exe'
$info.Arguments="-B translate.py $Source"
$info.RedirectStandardInput=$true
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$clock=[Diagnostics.Stopwatch]::StartNew()
$p=[Diagnostics.Process]::Start($info)
$inputText=if($Source -eq 'en'){'["Please close the window before you leave.","Welcome to screenshot translation."]'}else{'["欢迎使用截图翻译","离开前请关上窗户。"]'}
$b=[Text.Encoding]::UTF8.GetBytes($inputText)
$p.StandardInput.BaseStream.Write($b,0,$b.Length)
$p.StandardInput.Close()
$peak=0
while(!$p.WaitForExit(5)){$p.Refresh();$peak=[Math]::Max($peak,$p.PeakWorkingSet64)}
$p.StandardError.ReadToEnd()
$p.StandardOutput.ReadToEnd() | ConvertFrom-Json
"Peak MiB: $([Math]::Round($peak/1MB,1)), ms: $($clock.ElapsedMilliseconds)"
