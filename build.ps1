param([switch]$Test,[switch]$Stage,[switch]$CheckLanguages,[switch]$CheckLongText)
$target="SnapTranslate.exe"
if($Stage){$target="SnapTranslate.next.exe"}
if($Test){$target="SampleTest.exe";$extra=@("/define:TEST","Test.cs")}
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if((!$Test -and !$CheckLanguages -and !$CheckLongText) -or !(Test-Path ocr\ReadScreen.exe) -or (Get-Item OcrWorker.cs).LastWriteTimeUtc -gt (Get-Item ocr\ReadScreen.exe).LastWriteTimeUtc){
    & "$framework\csc.exe" /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:ocr\ReadScreen.exe OcrWorker.cs
    if($LASTEXITCODE){exit $LASTEXITCODE}
}
$refs = @('Foundation','Media','Graphics','Storage','Globalization') | ForEach-Object {"/r:$env:windir\System32\WinMetadata\Windows.$_.winmd"}
$kind="/target:winexe"
if($CheckLongText){$target="LongTextTest.exe";$extra=@("/main:LongTextTests","packaging\LongTextTests.cs");$kind="/target:exe"}
if($CheckLanguages){$target="LanguageTest.exe";$extra=@("/main:LanguageTests","packaging\LanguageTests.cs");$kind="/target:exe"}
& "$framework\csc.exe" /nologo /win32icon:app.ico $kind /platform:x64 /optimize+ /codepage:65001 /out:$target /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll $refs Engine.cs TextBatches.cs LocalOcr.cs Languages.cs App.cs Chip.cs OverlayExtras.cs Picture.cs Options.cs $extra
exit $LASTEXITCODE
