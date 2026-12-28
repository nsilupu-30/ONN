$sdk="$env:LOCALAPPDATA\Android\Sdk"
$android="$sdk\platforms\android-34\android.jar"
New-Item -ItemType Directory -Force obj\icons | Out-Null
javac --release 8 -cp $android -d obj\icons Icons.java
if($LASTEXITCODE){throw 'javac'}
& "$sdk\build-tools\36.0.0\d8.bat" --min-api 28 --lib $android --output obj\icons obj\icons\Icons.class
if($LASTEXITCODE){throw 'd8'}
