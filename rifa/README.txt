RIFA PONCEANO - TRANSFERENCIA BANCARIA

La rifa es independiente del facturador. Esta versión ofrece únicamente pago por transferencia, con confirmación manual del administrador. No abras ventas hasta ejecutar y verificar la migración rifa-transferencia.sql en el proyecto Supabase correcto.

PUBLICACIÓN Y CONFIGURACIÓN
- Publica admin-login.html, admin-login.js, admin-rifa.html, admin-rifa-transfer.js, rifa.html, rifa-transfer.js, rifa.css, banner-rifa.js y banner-rifa.css junto con el runtime-config.json público en /rifa/.
- runtime-config.json solo lleva supabaseUrl, supabaseAnonKey publicable y adminEmail. No incluyas contraseñas, PAYPAL_SECRET, service_role ni otros secretos.
- La página pública enlaza a admin-login.html. El UUID del administrador de Supabase Auth debe estar en public.rifa_admins.admin_uid; el acceso al panel y sus RPC se verifican en el servidor.
- Revisa y prueba rifa-transferencia.sql en un proyecto de prueba. El script revoca acceso directo de anon/authenticated a compradores y boletos, crea RPC protegidas y el índice único. Confirma que esas tablas pertenecen a la rifa y revisa que revocar esos permisos no afecte otra integración del proyecto.
- Se conservan los administradores existentes. Si autorizas otro, registra su UUID de Auth en public.rifa_admins.admin_uid respetando el esquema de id existente.
- Inicia sesión, configura precio, cantidad de boletos, sorteo y datos bancarios en el panel. La página permanece cerrada hasta guardar la configuración marcada como publicada.
- Las reservas no vencen automáticamente: el administrador debe confirmar el depósito o cancelar/liberar la reserva. Verifica los pagos en el banco antes de confirmarlos.
- runtime-config.json del repositorio contiene solo marcadores de posición. Sustitúyelos por URL, clave publicable y correo de administrador antes de desplegar; no subas el runtime-config.json local con secretos.

BANNER
- El banner está integrado en index.html y enlaza a rifa/rifa.html. La publicación del repositorio no implica que la rifa esté activa; primero configura Supabase y prueba con datos de prueba.
- Sirve el sitio por HTTPS. No publiques scripts SQL ni este README como páginas del sitio.
