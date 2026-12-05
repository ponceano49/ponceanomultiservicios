# Ponceano Multiservicios

Este repositorio contiene el backend de licencias (`PonceanoLicenciaAPI`), el sitio público y el cliente de escritorio/móvil (`PonceanoFacturador`).

El `Dockerfile` de la raíz sirve el sitio estático con Caddy y escucha en `PORT` (8080 por defecto). El servicio de licencias tiene un `Dockerfile` independiente en `PonceanoLicenciaAPI` y debe conservar ese directorio como raíz en Railway. No se incluyen los proyectos de código ni los scripts SQL en la imagen del sitio.

Para configurar, compilar y verificar el cliente, consulta `PonceanoFacturador\README.md` y `PonceanoFacturador\INTEGRACION-LICENCIAS.md`. No agregues claves de firma, contraseñas de publicación, tokens Firebase ni credenciales de servicios.
