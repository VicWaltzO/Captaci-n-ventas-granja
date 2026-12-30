# Ventas Granja

Prototipo de escritorio para capturar guías de venta en granja. Se ejecuta en Windows, guarda borradores en SQLite local y no necesita internet para capturar.

## Requisitos para compilar

- Windows 10/11
- .NET SDK 10
- Internet durante la primera restauración de NuGet

## Compilar y publicar

```powershell
dotnet build src/VentasGranja.Desktop/VentasGranja.Desktop.csproj -c Release
dotnet publish src/VentasGranja.Desktop/VentasGranja.Desktop.csproj -c Release --no-restore -p:PublishSingleFile=false -o artifacts/VentasGranja-v4
```

El ejecutable actualizado queda en `artifacts/VentasGranja-v4/VentasGranja.Desktop.exe`, junto a sus dependencias. Abre en una ventana normal de Windows, redimensionable y con los controles estándar. Requiere el runtime de escritorio .NET 10; la PC actual ya lo tiene instalado.

## Datos locales

La base de datos se crea en `%LOCALAPPDATA%\VentasGranja\ventas.db`. Los borradores se guardan automáticamente al editar y al cerrar la app.

## Estado del prototipo

Incluye una primera pantalla para datos generales, galpones, tablas separadas de machos y hembras (hasta 100 taras por sexo), tandas brutas, conceptos de Buche/Reposición y pagos múltiples. Los datos son locales. La sincronización, listado consolidado de guías, edición auditada de guías confirmadas y migración de la base a tablas normalizadas siguen pendientes antes de usarlo como sistema operativo de producción.
