$ErrorActionPreference='Stop'
$sdk="$env:LOCALAPPDATA\Android\Sdk"
$jar="$sdk\platforms\android-34\android.jar"
$bin="$sdk\build-tools\36.0.0"
$out="$PSScriptRoot\..\obj\board"
New-Item -ItemType Directory -Force "$out\res\drawable-nodpi","$out\classes" | Out-Null
Add-Type -AssemblyName System.Drawing
$image=[Drawing.Bitmap]::new(320,180)
$g=[Drawing.Graphics]::FromImage($image)
$g.Clear([Drawing.Color]::FromArgb(25,22,44))
$g.TextRenderingHint='AntiAliasGridFit'
$g.DrawString('▶',[Drawing.Font]::new('Segoe UI Symbol',36),[Drawing.Brushes]::Plum,125,18)
$g.DrawString('Mi cartelera',[Drawing.Font]::new('Segoe UI',26,[Drawing.FontStyle]::Bold),[Drawing.Brushes]::White,24,86)
$image.Save("$out\res\drawable-nodpi\banner.png",[Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$image.Dispose()
function RunTool($tool){& $tool @args; if($LASTEXITCODE){throw $tool}}
RunTool javac --release 8 -encoding UTF-8 -cp $jar -d "$out\classes" "$PSScriptRoot\Board.java"
RunTool "$bin\aapt2.exe" compile --dir "$out\res" -o "$out\resources.zip"
RunTool "$bin\aapt2.exe" link -I $jar --manifest "$PSScriptRoot\AndroidManifest.xml" -o "$out\raw.apk" "$out\resources.zip"
RunTool "$bin\d8.bat" --min-api 28 --lib $jar --output $out "$out\classes\local\onn\cartelera\Board.class"
RunTool jar uf "$out\raw.apk" -C $out classes.dex
RunTool "$bin\zipalign.exe" -f 4 "$out\raw.apk" "$out\aligned.apk"
RunTool "$bin\apksigner.bat" sign --ks "$HOME\.android\debug.keystore" --ks-key-alias androiddebugkey --ks-pass pass:android --out "$out\Cartelera.apk" "$out\aligned.apk"
RunTool "$bin\apksigner.bat" verify "$out\Cartelera.apk"
