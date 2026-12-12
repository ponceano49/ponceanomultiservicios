# Plantillas de inventario por giro comercial

## Configuración inicial

Al abrir Inventario/Artículos con una cuenta nueva y sin productos, el sistema ofrece seleccionar el giro del negocio o cargar el inventario manualmente. La selección se guarda por usuario y no se vuelve a mostrar automáticamente cuando el usuario marca carga manual o confirma una plantilla.

El botón Plantilla permite volver a elegir un giro y cargar una nueva plantilla sin afectar los productos existentes.

## Giros incluidos

- Farmacia
- Licorería
- Ferretería
- Colmado
- Restaurante
- Almacén
- Servicios profesionales

Cada giro contiene códigos, nombres, categorías y precios de venta/costo iniciales. Estos ejemplos son datos operativos editables; no representan catálogos oficiales ni deben utilizarse como precios fiscales definitivos.

## Edición antes de confirmar

Antes de cargar los productos, el usuario puede:

- editar código, nombre, categoría, precio de venta y precio de costo;
- agregar productos;
- eliminar productos sugeridos;
- cancelar la configuración.

Al confirmar, se guardan la configuración del giro y la plantilla en las tablas GiroComercial y PlantillaProducto. También se crean artículos nuevos en Inventario. Los códigos existentes se omiten para evitar duplicados.

## Persistencia y seguridad

- La configuración se registra por usuario/cliente.
- Los productos de plantilla se conservan para revisión y mantenimiento.
- La carga inicial no modifica ni elimina artículos ya existentes.
- Al confirmar se mantiene el ITBIS predeterminado de 18% hasta que el usuario lo revise en cada artículo.

## Próxima integración

La importación masiva desde Excel/CSV ampliará la carga inicial y permitirá reemplazar o actualizar datos. Las plantillas no generan reportes fiscales ni movimientos contables por sí mismas.
