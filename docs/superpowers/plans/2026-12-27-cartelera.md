# Mi cartelera Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Preparar las tres vistas aprobadas en un APK local.

**Architecture:** Mantener la Activity y el JSON del editor. Usar SharedPreferences para lista, intereses y clasificación local.

**Tech Stack:** Java 8, Android 28–34, PowerShell.

**Spec:** [Diseño](../specs/2026-12-27-cartelera-design.md)

## Global Constraints

Español, navegación con mando, sin instalación física ni cambio de inicio. Sin enviar historial.

## Review Focus

Catálogo vacío, portadas ausentes, app no instalada, recuperación del foco y persistencia tras reiniciar.

### 1. Inicio y navegación — Cartelera/Board.java

- [ ] Comprobar en `display(JSONArray)` la ausencia de cabecera navegable y la posición de apps.
- [ ] Colocar la primera fila con títulos antes de `appShelf(LinearLayout)`, con cuatro portadas completas a 16:9 y foco visible. Ofrecer búsqueda, lista y ajustes.
- [ ] Ejecutar `./Cartelera/build.ps1`; comprobar en emulador vacío que se llega a Apps y con portadas ausentes que se identifica el título.

### 2. Ficha y sugerencias — Cartelera/Board.java y AndroidManifest.xml

- [ ] Probar que OK en tarjeta lleva a ficha, Atrás devuelve foco y una app ausente muestra aviso.
- [ ] Añadir ficha y preferencias por enlace; usar aperturas e intereses para ordenar `suggestions(LinearLayout,JSONArray)` y explicar el criterio con datos reales.
- [ ] Compilar, verificar firma y probar lista tras reinicio, flechas y Atrás en emulador aislado. Guardar capturas. No ejecutar comandos contra el Onn.
