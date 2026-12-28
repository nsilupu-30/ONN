# SDD ledger — plan: docs/superpowers/plans/2026-12-27-cartelera.md
Pre-flight: 1 y 2 comparten JSON de filas y tarjetas. Mantener el contrato de Windows.
Ruling: trabajo local sin Git, comprobaciones en emulador y revisión final de archivos.
Ruling: usar la primera fila configurada con títulos para respetar el orden del editor. No inventar popularidad global ni sinopsis ausentes.
Ruling: retirar la publicación experimental y WRITE_EPG_DATA: las filas ahora se presentan en la app. No se publican en Google TV.
Revisión independiente: comprobar datos sin portada y primera fila vacía, evitar el modo táctil durante la prueba de foco y verificar intereses tras el reinicio.
Compilación: firma v3 verificada y APK idéntico en la salida de .NET. El emulador usa una imagen móvil en horizontal porque no hay imagen Android TV en el SDK.
Task 1: complete. `Cartelera/check.ps1 emulator-5588 -Catalogo` comprobó el catálogo vacío, cabecera, apps y navegación. Las capturas revelaron recorte excesivo de póster vertical en F1. Se separó la composición vertical de la horizontal.
Task 2: `check.ps1 -Catalogo` comprobó los 17 títulos, el foco al volver, el aviso para app ausente, lista e intereses tras reiniciar. Se añadió prueba con datos controlados para el historial.
Task 2: complete. El APK final pasó `check.ps1 emulator-5588 -Catalogo` y `check.ps1 emulator-5588`, incluyendo la primera fila vacía, títulos sin portada e historial tras reinicio. Se revisaron las capturas en 1280×720 y se repitió la del inicio sin notificaciones. Pendiente de autorización para cualquier instalación en el Onn físico.
