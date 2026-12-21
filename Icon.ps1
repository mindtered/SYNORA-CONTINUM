Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$source=New-Object System.Windows.Media.DrawingVisual
$d=$source.RenderOpen()
$d.DrawRoundedRectangle([System.Windows.Media.BrushConverter]::new().ConvertFromString('#101318'),$null,[System.Windows.Rect]::new(0,0,128,128),18,18)
$d.DrawGeometry([System.Windows.Media.BrushConverter]::new().ConvertFromString('#65DDEB'),$null,[System.Windows.Media.Geometry]::Parse('M34 22H114L94 46H14Z M14 52H94L114 76H34Z M34 82H114L94 106H14Z'))
$d.Close()
$bmp=[System.Windows.Media.Imaging.RenderTargetBitmap]::new(128,128,96,96,[System.Windows.Media.PixelFormats]::Pbgra32)
$bmp.Render($source)
$enc=[System.Windows.Media.Imaging.PngBitmapEncoder]::new()
$enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bmp))
$buf=[IO.MemoryStream]::new()
$enc.Save($buf)
$outFile=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\src\Synora.ico"))
try{
    $outFile.Write([byte[]](0,0,1,0,1,0,128,128,0,0,1,0,32,0))
    $outFile.Write([int]$buf.Length)
    $outFile.Write([int]22)
    $outFile.Write($buf.ToArray())
}finally{$outFile.Dispose();$buf.Dispose()}

