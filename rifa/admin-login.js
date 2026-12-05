(() => {
  const $ = id => document.getElementById(id);
  const status = (message, kind = '') => {
    $('login-status').textContent = message;
    $('login-status').className = `notice status-line${kind ? ` notice-${kind}` : ''}`;
  };

  document.addEventListener('DOMContentLoaded', async () => {
    try {
      const response = await fetch('runtime-config.json', { cache: 'no-store' });
      if (!response.ok) throw new Error('Configura runtime-config.json con los datos públicos de Supabase.');
      const config = await response.json();
      if (!/^https:\/\/[a-z0-9-]+\.supabase\.co$/i.test(config.supabaseUrl || '') || !String(config.supabaseAnonKey || '').startsWith('sb_publishable_')) throw new Error('Configuración de Supabase inválida. Nunca uses service_role en el navegador.');
      if (!window.supabase?.createClient) throw new Error('No se pudo cargar Supabase JS.');
      if (typeof config.adminEmail !== 'string' || !config.adminEmail.trim()) throw new Error('Configura adminEmail con el correo de la cuenta autorizada en runtime-config.json.');
      const client = window.supabase.createClient(config.supabaseUrl, config.supabaseAnonKey);
      $('login-form').addEventListener('submit', async event => {
        event.preventDefault();
        $('login-button').disabled = true;
        status('Verificando acceso…');
        try {
          if ($('admin-user').value.trim() !== 'ponceanoadmin') throw new Error('Usuario o contraseña incorrectos');
          const { data: login, error } = await client.auth.signInWithPassword({ email: config.adminEmail.trim(), password: $('admin-password').value });
          $('admin-password').value = '';
          if (error || !login?.user) {
            console.error('Falló el inicio de sesión en Supabase', error);
            if (error?.code === 'invalid_credentials') throw new Error('Usuario o contraseña incorrectos');
            throw new Error('No se pudo iniciar sesión. Revisa la conexión y la configuración de Supabase.');
          }
          const { data: isAdmin, error: adminError } = await client.rpc('rifa_es_admin');
          if (adminError || isAdmin !== true) {
            const { error: signOutError } = await client.auth.signOut();
            if (signOutError) {
              console.error('No se pudo cerrar la sesión', signOutError);
              throw new Error('No se pudo cerrar la sesión después de verificar el acceso. Cierra sesión antes de continuar.');
            }
            if (adminError || isAdmin !== false) {
              console.error('Falló la verificación de administrador', adminError);
              throw new Error('El inicio de sesión fue correcto, pero no se pudo verificar el permiso de administrador.');
            }
            throw new Error('Tu cuenta no tiene permisos de administrador para acceder a este panel');
          }
          location.replace('admin-rifa.html');
        } catch (error) {
          console.error('Error de acceso administrativo', error);
          status(error.message || 'No se pudo verificar el acceso.', 'error');
          $('login-button').disabled = false;
        }
      });
      $('login-button').disabled = false;
      status('Introduce tus datos de administrador.');
    } catch (error) {
      console.error('No se pudo inicializar el acceso administrativo', error);
      status(error.message || 'No se pudo inicializar el acceso.', 'error');
    }
  });
})();
