Add-Type -AssemblyName System.Drawing
$bitmap=[Drawing.Bitmap]::new(64,64)
$g=[Drawing.Graphics]::FromImage($bitmap)
$g.SmoothingMode='AntiAlias'
$g.FillEllipse([Drawing.Brushes]::Tomato,0,0,64,64)
$pen=[Drawing.Pen]::new([Drawing.Color]::White,4)
foreach($x in 14,50){foreach($y in 14,50){
$g.DrawLine($pen,$x,$y,($x+[Math]::Sign(32-$x)*10),$y)
$g.DrawLine($pen,$x,$y,$x,($y+[Math]::Sign(32-$y)*10))
}}
$font=[Drawing.Font]::new("Arial",23,[Drawing.FontStyle]::Bold)
$g.DrawString("A",$font,[Drawing.Brushes]::White,16,14)
$file=[IO.File]::Create("$PWD\app.ico")
[Drawing.Icon]::FromHandle($bitmap.GetHicon()).Save($file)
$file.Close()
