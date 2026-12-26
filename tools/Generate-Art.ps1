# Original schematic controller artwork; no third-party photography.
param([string]$Destination=(Join-Path $PSScriptRoot '..\assets'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$Destination=[IO.Path]::GetFullPath($Destination)
New-Item -ItemType Directory -Path $Destination -Force|Out-Null
function Brush([string]$hex){[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($hex))}
function Pen([string]$hex,[float]$width){[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($hex),$width)}
function RoundRect($g,[float]$x,[float]$y,[float]$w,[float]$h,[float]$radius,[string]$fill,[string]$line){
    $p=[Drawing.Drawing2D.GraphicsPath]::new();$d=$radius*2
    $p.AddArc($x,$y,$d,$d,180,90);$p.AddArc($x+$w-$d,$y,$d,$d,270,90)
    $p.AddArc($x+$w-$d,$y+$h-$d,$d,$d,0,90);$p.AddArc($x,$y+$h-$d,$d,$d,90,90);$p.CloseFigure()
    $b=Brush $fill;$n=Pen $line 1.4;$g.FillPath($b,$p);$g.DrawPath($n,$p);$b.Dispose();$n.Dispose();$p.Dispose()
}
function Disk($g,[float]$x,[float]$y,[float]$r,[string]$fill,[string]$line){
    $b=Brush $fill;$n=Pen $line 1.5;$g.FillEllipse($b,$x-$r,$y-$r,$r*2,$r*2);$g.DrawEllipse($n,$x-$r,$y-$r,$r*2,$r*2);$b.Dispose();$n.Dispose()
}
$layouts=@()
foreach($model in @('DualSense','DualShock 4','Xbox Series','Xbox One')){
    $ps=$model.StartsWith('Dual')
    $name=$model.ToLowerInvariant().Replace(' ','-')+'-diagram.png'
    $bmp=[Drawing.Bitmap]::new(1000,700,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g=[Drawing.Graphics]::FromImage($bmp);$g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([Drawing.Color]::Transparent);$g.ScaleTransform(2,2)
    $body=if($model -eq 'DualSense'){'#687B92'}elseif($model -eq 'Xbox Series'){'#3A4859'}else{'#465267'}
    $edge='#182535';$inner='#1D2939';$high='#8494AA';$ink='#111A27'
    RoundRect $g 64 20 100 60 13 $inner $high
    RoundRect $g 336 20 100 60 13 $inner $high
    $p=[Drawing.Drawing2D.GraphicsPath]::new()
    $p.StartFigure();$p.AddBezier(90,45,130,34,175,40,196,45)
    $p.AddLine(196,45,304,45);$p.AddBezier(304,45,330,40,370,34,410,45)
    $p.AddBezier(410,45,453,55,467,113,478,195)
    $p.AddBezier(478,195,494,282,479,327,443,326)
    $p.AddBezier(443,326,401,331,389,266,359,236)
    $p.AddBezier(359,236,338,219,316,219,294,221)
    $p.AddLine(294,221,206,221)
    $p.AddBezier(206,221,184,219,162,219,141,236)
    $p.AddBezier(141,236,111,266,99,331,57,326)
    $p.AddBezier(57,326,21,327,6,282,22,195)
    $p.AddBezier(22,195,33,113,47,55,90,45);$p.CloseFigure()
    $b=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.RectangleF]::new(0,30,500,310),[Drawing.ColorTranslator]::FromHtml($body),[Drawing.ColorTranslator]::FromHtml('#293747'),90.0)
    $n=Pen $high 2.4;$g.FillPath($b,$p);$g.DrawPath($n,$p);$n.Dispose();$b.Dispose();$p.Dispose()
    if($ps){
        $points=@(@(150,66),@(350,66),@(180,165),@(320,165),@(100,110,25),@(400,77),@(367,110),@(433,110),@(400,143))
        RoundRect $g 172 52 156 69 13 $inner $high
        RoundRect $g 182 61 136 51 8 '#2C3D4F' '#465C74'
        $cam=209
    } else {
        $points=@(@(214,93),@(286,93),@(112,100),@(320,170),@(181,180,24),@(400,77),@(367,110),@(433,110),@(400,143))
        Disk $g 250 58 18 $inner $high
        if($model -eq 'Xbox Series'){Disk $g 250 126 8 $inner $high}
        $cam=138
    }
    foreach($i in 0,1){$q=$points[$i];RoundRect $g ($q[0]-13) ($q[1]-8) 26 16 5 $ink $high}
    foreach($i in 2,3){$q=$points[$i];Disk $g $q[0] $q[1] 35 $edge $high;Disk $g $q[0] $q[1] 26 $inner '#52647C'}
    $q=$points[4];$x=$q[0];$y=$q[1]
    Disk $g $x $y 36 $edge $high
    RoundRect $g ($x-33) ($y-10) 66 20 5 $inner '#65748B'
    RoundRect $g ($x-10) ($y-33) 20 66 5 $inner '#65748B'
    foreach($i in 5,6,7,8){$q=$points[$i];Disk $g $q[0] $q[1] 15 $ink '#667A90'}
    $g.Dispose();$bmp.Save((Join-Path $Destination $name),[Drawing.Imaging.ImageFormat]::Png);$bmp.Dispose()
    $layouts+=@{Title=$model;Photo=$name;Family=$(if($ps){'PS'}else{'Xbox'});Clip='M 0,0 L 500,0 500,350 0,350 Z';Left=114;Right=386;CameraY=$cam;Points=$points}
}
$layouts|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $Destination 'layouts.json') -Encoding utf8
