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
          if ($('admin-user').value.trim() !== 'ponceanoadmin') throw new Error('Usuario o contraseña incorrectos.');
          const { data: login, error } = await client.auth.signInWithPassword({ email: config.adminEmail.trim(), password: $('admin-password').value });
          $('admin-password').value = '';
          if (error || !login.user) throw new Error('Usuario o contraseña incorrectos, o no se pudo iniciar sesión.');
          const { data: admin, error: adminError } = await client.from('rifa_admins').select('user_id').eq('user_id', login.user.id).maybeSingle();
          if (adminError || !admin) {
            const { error: signOutError } = await client.auth.signOut();
            if (signOutError) throw signOutError;
            if (adminError) throw adminError;
            throw new Error('Esta cuenta no está autorizada para administrar la rifa.');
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
