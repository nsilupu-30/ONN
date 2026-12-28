param([Parameter(Mandatory)][ValidatePattern('^emulator-\d+$')]$serial,[switch]$Catalogo)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$adb="$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe"
if((& $adb -s $serial emu avd name)[0].Trim() -ne 'OnnLocal'){throw 'Solo se permite el emulador de pruebas OnnLocal'}
function shot($name){
    if(!$Catalogo){$name="sin-portada-$name"}
    & $adb -s $serial exec-out screencap -p > "$PSScriptRoot/../obj/onn-test/15-$name.png"
}
function tv {
    $r=& "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe" -s $serial shell @args
    if($LASTEXITCODE){throw "Falló $args"}
    $r
}
function ui {
    $dump=tv 'rm -f /data/local/tmp/cartelera.xml; uiautomator dump /data/local/tmp/cartelera.xml >/dev/null; cat /data/local/tmp/cartelera.xml'
    $xml=($dump -join '') -replace '</hierarchy>.*','</hierarchy>'
    if(!$xml.Contains('</hierarchy>')){throw 'Android no entregó la vista activa'}
    [xml]$xml
}
function require($word){
    $doc=ui
    if(!$doc.OuterXml.Contains($word)){throw "Falta $word. Visibles: $($doc.SelectNodes('//node[string-length(@text)>0]') | % text)"}
    $doc
}
function click($word){
    $node=(ui).SelectNodes("//node[@clickable='true']") | Where-Object {$_.text -eq $word -or $_.'content-desc' -eq $word} | Select-Object -First 1
    if(!$node -or $node.bounds -notmatch '\[(\d+),(\d+)\]\[(\d+),(\d+)\]'){throw "No se ve $word"}
    tv input tap ([int](([int]$Matches[1]+[int]$Matches[3])/2)) ([int](([int]$Matches[2]+[int]$Matches[4])/2))
}
$id='local.onn.cartelera'
tv pm clear $id | Out-Null
tv am start -W -n "$id/.Board" | Out-Null
$null=require 'Inicio'
click 'Apps'
$null=require 'Tus apps'
click 'Inicio'
$json='[{"id":"local.vacia","name":"Vacía","cards":[]},{"id":"local.ausente","name":"Prueba","cards":[{"title":"Sin portada","url":"https://example.org/1"},{"title":"Otra","url":"https://example.org/2"}]}]'
if($Catalogo){$json=Get-Content "$env:LOCALAPPDATA\OnnControlCenter\cartelera.json" -Raw}
$payload=[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($json)).Replace('+','-').Replace('/','_').TrimEnd('=')
tv am start -W -n "$id/.Board" --es board $payload | Out-Null
click 'GUARDAR'
$title=($json|ConvertFrom-Json | Where-Object {$_.cards.Count} | Select-Object -First 1).cards[0].title
$null=require 'Más información'
if($Catalogo){
    click 'Películas'
    $null=require 'F1 La Película'
    click 'Series'
    $null=require 'Ted Lasso'
    click 'Inicio'
}
tv input keyevent 19
$null=require 'Más información'
shot 'inicio'
tv input keyevent 20 20
tv input keyevent 22 21
# Intervalos medidos desde el último cambio de foco, sin pulsar OK.
$timer=[Diagnostics.Stopwatch]::StartNew()
Start-Sleep -Milliseconds 2000
shot 'antes'
if($timer.ElapsedMilliseconds -ge 3000){throw 'Captura demasiado lenta para verificar el umbral'}
Start-Sleep -Milliseconds (3300-$timer.ElapsedMilliseconds)
$doc=require 'Ver en la app'
if(!$doc.OuterXml.Contains($title)){throw 'Se abrió la ficha anterior'}
shot 'ficha'
tv input keyevent 4
Start-Sleep -Milliseconds 3200
$doc=require $title
if(!$doc.SelectSingleNode("//node[@focused='true' and @content-desc='$title']")){throw 'No se alcanzó el primer título'}
if($Catalogo -and $doc.SelectSingleNode("//node[@content-desc='$title']//node[@text='$title']")){throw 'Título visible en la tarjeta'}
if(!$Catalogo -and !$doc.SelectSingleNode("//node[@text='$title']")){throw 'Falta título de respaldo'}
shot 'portadas'
tv input keyevent 23
$null=require 'Ver en la app'
tv input keyevent 22 23
$null=require 'Quitar de mi lista'
tv input keyevent 22 23
$null=require 'Ya me interesa'
tv input keyevent 4
$doc=require $title
if(!$doc.SelectSingleNode("//node[@focused='true' and @content-desc='$title']")){throw 'Foco perdido'}
tv input keyevent 22
tv input keyevent 21
tv input keyevent 23
$null=require 'Quitar de mi lista'
click 'Ver en la app'
$null=require 'no está instalada'
tv am force-stop $id
tv am start -W -n "$id/.Board" | Out-Null
$null=require "Porque te interesa $title"
tv input keyevent 20 20
$null=require "Porque te interesa $title"
shot 'sugerencias'
tv input keyevent 4
click 'Mi lista'
$null=require $title
click $title
$null=require 'Ya me interesa'
if(!$Catalogo){
    tv input keyevent 4
    $fixture=$json.Replace('local.ausente','com.android.chrome')
    $encoded=[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($fixture)).Replace('+','-').Replace('/','_').TrimEnd('=')
    tv am start -W -n "$id/.Board" --es board $encoded | Out-Null
    click 'GUARDAR'
    click $title
    click 'Ver en la app'
    tv am force-stop com.android.chrome
    tv am force-stop $id
    tv am start -W -n "$id/.Board" | Out-Null
    $null=require "Porque abriste $title"
    'OK: historial de apertura tras reinicio.'
}
'OK: navegación, ficha, app ausente, lista persistente.'
