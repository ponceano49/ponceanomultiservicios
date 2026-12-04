RIFA PONCEANO - ACCESO Y BANNER

La rifa es independiente del facturador. No se ha desplegado ni se ha probado con Supabase o PayPal de producción. No aceptes pagos reales hasta completar la configuración y las pruebas descritas en C:\Facturador\PonceanoFacturador\Rifa\README.txt.

ACCESO DE ADMINISTRADOR
- Publica admin-login.html, admin-login.js, admin-rifa.html, admin-rifa.js, rifa.html, rifa.js, rifa.css y runtime-config.json juntos en /rifa/.
- En runtime-config.json agrega la propiedad "adminEmail" con el correo de la cuenta administradora de Supabase Auth. Este archivo es público: no incluyas allí contraseñas, secretos de PayPal ni claves service_role. El formulario utiliza el usuario ponceanoadmin y la contraseña de esa cuenta.
- Crea la cuenta de Supabase Auth y autoriza su UUID en public.rifa_admins. La contraseña se configura directamente en Supabase Auth, nunca en los archivos de la página.
- La página pública enlaza al formulario admin-login.html. El acceso directo al panel sin sesión redirige a la rifa. La protección real depende de aplicar y verificar rifa-schema.sql y sus políticas RLS en el proyecto Supabase correcto; ocultar el panel en el navegador no protege por sí solo los datos.
- El administrador puede subir fotos JPG, PNG o WebP de hasta 5 MB, reordenarlas, sustituirlas y eliminarlas. La primera foto de la galería se usa en el banner.

BANNER DE LA PÁGINA PRINCIPAL
- El banner está integrado en la copia local de C:\Users\ponce\Desktop\Pagina Web\index.html; no se ha publicado en Internet.
- Publica index.html junto con los archivos web de esta carpeta en /rifa/. El banner usa la primera foto de la galería de Supabase; si no hay foto, muestra un aviso. No publiques rifa-schema.sql ni este README como archivos web.
- El archivo runtime-config.json contiene valores de ejemplo y requiere configuración pública válida. La Edge Function y sus secretos deben desplegarse por separado como se indica en el README del paquete original.
- El sitio debe servirse por HTTPS; prueba el banner, el inicio de sesión, autorización, cierre de sesión y galería en un entorno de prueba antes de publicar.
