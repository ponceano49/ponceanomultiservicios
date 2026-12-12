# Importación de clientes y productos

## Uso

Abre **Importar datos** desde el menú principal. Selecciona Clientes o Productos/Inventario, carga un archivo `.csv` o `.xlsx`, revisa la vista previa y confirma. El sistema importa únicamente filas válidas que no estén duplicadas. Las filas con errores y duplicados se muestran y se omiten; la importación confirmada se registra en el historial.

También se puede abrir la importación desde la acción Importar de Artículos. Se aceptan archivos de hasta 10 MB y hasta 10,000 registros. En libros Excel se analiza la primera hoja usada.

## Plantilla de clientes

Columnas del archivo generado:

| Columna | Requerida | Validación |
|---|---:|---|
| `Nombre` | Sí | No vacío; máximo 250 caracteres |
| `RNC/Cédula` | No | Máximo 20 caracteres; si es numérico, 9 o 11 dígitos |
| `Teléfono` | No | Máximo 50 caracteres |
| `Correo` | No | Debe tener formato de correo si se indica; máximo 254 caracteres |
| `Dirección` | No | Máximo 500 caracteres |

Se detectan duplicados por RNC/Cédula normalizado (sin separadores y sin distinguir mayúsculas). Un identificador vacío no se usa como clave de duplicado.

## Plantilla de productos / inventario

| Columna | Requerida | Validación |
|---|---:|---|
| `Código` | Sí | No vacío; máximo 50 caracteres; no repetido |
| `Descripción` | Sí | No vacía; máximo 250 caracteres |
| `Precio` | Sí | Importe no negativo |
| `ITBIS` | Sí | Número entre 0 y 100 |
| `Inventario` | Sí | Entero no negativo |
| `StockMínimo` | No | Entero no negativo; por defecto 0 |
| `ÚltimoCosto` | No | Importe no negativo; por defecto 0 |
| `TipoBienServicio` | No | `Bienes`, `Servicios` o `Pendiente`; por defecto `Pendiente` |

El código se compara sin distinguir mayúsculas, tanto contra el inventario existente como entre las filas del archivo. CSV acepta separador coma o punto y coma, campos entre comillas dobles y números decimales con punto o coma. Los archivos XLSX pueden tener valores de celda numéricos o texto.

## Vista previa e historial

La vista previa indica cantidad de filas válidas, con errores y duplicadas, y muestra hasta 100 filas para revisión. Confirmar importa el conjunto válido en una transacción SQLite; no se importan filas inválidas o duplicadas. La tabla `ImportacionDatosHistorial` conserva, por usuario, fecha, tipo de datos, nombre del archivo y totales de válidos, errores, duplicados e importados. No se almacenan los archivos cargados.

Los clientes y productos usan las tablas existentes de la aplicación. Esta funcionalidad no actualiza ni elimina registros existentes; los duplicados se omiten. Revise las columnas y montos antes de confirmar. Los formatos CSV/XLSX generados por terceros pueden interpretar valores según su configuración regional.
