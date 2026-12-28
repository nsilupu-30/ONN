# Onn Control Center + Mi cartelera

Suite de gestión para **Onn 4K Google TV** compuesta por una aplicación de escritorio para Windows (**Onn Control Center**) y una interfaz nativa para Android TV (**Mi cartelera**).

## Características

### Mi cartelera (Android TV · `Cartelera/Board.java`)
- **Diseño panorámico estilo 1Flow**: Hero cinematográfico a ancho completo con fondo ambiental extraído automáticamente del color de la portada destacada.
- **Barra «Tus apps» estilo Google TV**: Íconos circulares con nombre debajo, elevación suave y halo luminoso del color dominante de cada app al enfocar.
- **Navegación 100 % por mando (D-Pad)**: Pestañas (*Inicio, TV en vivo, Películas, YouTube, Apps, Mi lista, Buscar, Ajustes*).
- **Ficha emergente animada**: Se abre automáticamente al mantener el foco (2 s) o al pulsar **OK**, con portada a recuadro completo, soporte de tráiler nativo (`VideoView` con sonido) y acceso rápido a **Tráiler (ES)** en SmartTube.
- **Persistencia local**: Guarda *Mi lista*, intereses e historial de aperturas en el dispositivo.

### Onn Control Center (Windows WPF · .NET 10)
- Conexión inalámbrica por **ADB** (detección automática en red local).
- **Editor de Mi cartelera** (`--board`): organiza filas, añade títulos y envía el catálogo al Onn en un clic.
- **Gestión de apps**: inventario, instalación de APKs verificando arquitectura (`armeabi-v7a` / `arm64-v8a`) y Android mínimo, diagnóstico de cierres (`exit-info`) y control remoto / espejo de pantalla.

## Requisitos

- **Windows 10/11 (x64)** con [.NET 10 SDK](https://dotnet.microsoft.com/) (solo para compilar; el ejecutable portable es autocontenido).
- **Android SDK** (`platform-tools/adb.exe`, `platforms/android-34` y `build-tools/36.0.0`) para compilar `Cartelera.apk` y conectar con el Onn.
- **Depuración inalámbrica** activada en el Onn 4K Google TV.

## Compilación y uso

```powershell
# Compilar Onn Control Center + Cartelera.apk
dotnet build OnnCenter.csproj -c Release

# Generar ejecutable portable para otra PC Windows (win-x64)
dotnet publish OnnCenter.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o entrega/OnnControlCenter-win-x64

# Compilar solo el APK de Mi cartelera
./Cartelera/build.ps1

# Instalar Mi cartelera en el Onn por ADB
adb install -r obj/board/Cartelera.apk
```

## Vistas previas

![Onn Control Center](preview.png)
![Editor Mi cartelera](cartelera.png)
