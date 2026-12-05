RIFA PONCEANO - VERSIÓN SOLO TRANSFERENCIA

ALCANCE
- La página pública reserva boletos con una RPC transaccional.
- Solo se acepta transferencia bancaria; el administrador confirma manualmente después de verificar el depósito.
- Las reservas no vencen automáticamente. El panel permite confirmar o cancelar/liberar cada boleto.
- PayPal, webhooks y Edge Functions no se utilizan en esta versión.

PASOS PARA CONFIGURAR SUPABASE
1. Haz una copia de seguridad de la base y confirma que public.compradores y public.boletos son tablas dedicadas a esta rifa. La migración revoca permisos directos anon/authenticated a esas dos tablas; esto podría afectar otra integración que las use directamente.
2. Revisa rifa-transferencia.sql y pruébalo primero en un proyecto Supabase de prueba. Abortará si detecta duplicados activos o UUID de admin_uid sin cuenta Auth.
3. Se conserva el administrador existente. Si necesitas añadir otro, registra su UUID de Auth en public.rifa_admins.admin_uid respetando el esquema de id existente. Consulta PRUEBAS-transferencia.txt en la carpeta Rifa del workspace.
4. Configura runtime-config.json solo con supabaseUrl y la clave sb_publishable_. Este archivo es público. Nunca pongas aquí PAYPAL_SECRET, service_role ni contraseñas.
5. Publica los archivos HTML, CSS y JS en /rifa/ por HTTPS, configura los valores públicos reales en runtime-config.json y entra en admin-login.html con el correo de Supabase Auth.
6. Desde el panel, configura precio, moneda, cantidad, fecha del sorteo, datos bancarios y contacto. Mantén desmarcada la publicación hasta verificar todo; después marca Publicar/abrir y guarda.

PRUEBAS ANTES DE ABRIR VENTAS
- Comprueba que un visitante puede consultar configuración y disponibilidad sin leer compradores/cédulas.
- Intenta reservar el mismo número simultáneamente en dos navegadores: solo una reserva debe tener éxito.
- Comprueba que el modo automático y el manual crean todos los boletos o ninguno.
- Comprueba que usuarios no administradores no pueden listar compradores, cambiar configuración ni confirmar pagos.
- Como administrador, confirma una transferencia de prueba y libera otra; verifica que el estado y la disponibilidad cambian correctamente.
- Elimina datos de prueba solo después de comprobar el resultado.

GALERÍA DE FOTOS
- La página principal y la página de la rifa muestran un carrusel con controles manuales, pausa y avance automático cada cinco segundos. Usan la lista fotos-rifa.js y las imágenes de fotos-vehiculo. Si la lista está vacía, el banner intenta consultar fotos_vehiculo en Supabase.
- La lista contiene ocho posiciones, incluyendo imágenes repetidas. Para cambiar el orden o las fotos, actualiza esa lista y publica los archivos de nuevo.
- La administración de la galería desde el panel todavía no está disponible; requiere implementar y verificar Storage y sus políticas de acceso.

LIMITACIONES CONOCIDAS
- Cada boleto reservado permanece reservado hasta confirmarlo o cancelarlo desde el panel; no hay expiración automática.
- Se almacenan datos personales. Revisa obligaciones de privacidad, retención y acceso antes de publicar.
- La migración es un artefacto para que el propietario la revise y ejecute; no ha sido aplicada a Supabase desde este entorno.
