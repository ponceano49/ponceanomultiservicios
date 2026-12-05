(() => {
  'use strict';

  const firebaseApiKey = 'AIzaSyC2ilykA8wtdIXwEpl7pQ5eMJTRe1DZO18';
  const apiBase = 'https://ponceanomultiservicios-production.up.railway.app';
  const $ = id => document.getElementById(id);
  const state = { token: null, email: null };
  const show = (element, value) => element.classList.toggle('hidden', !value);
  const status = (message, error = false) => {
    $('status').textContent = message;
    $('status').classList.toggle('error', error);
  };
  const request = async (path, options = {}) => {
    if (!state.token) throw new Error('Inicia sesión para continuar.');
    const response = await fetch(`${apiBase}${path}`, {
      ...options,
      headers: { Authorization: `Bearer ${state.token}`, ...(options.body ? { 'Content-Type': 'application/json' } : {}), ...options.headers }
    });
    const body = await response.json().catch(() => ({}));
    if (!response.ok) throw new Error(body.error || `El servidor respondió HTTP ${response.status}.`);
    return body;
  };
  const firebaseSignIn = async (email, password) => {
    const response = await fetch(`https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key=${firebaseApiKey}`, {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password, returnSecureToken: true })
    });
    const result = await response.json();
    if (!response.ok) throw new Error(result.error?.message === 'EMAIL_NOT_FOUND' || result.error?.message === 'INVALID_PASSWORD' || result.error?.message === 'INVALID_LOGIN_CREDENTIALS'
      ? 'Correo o contraseña incorrectos.' : 'Firebase no pudo iniciar sesión. Revisa la cuenta e inténtalo de nuevo.');
    const accountResponse = await fetch(`https://identitytoolkit.googleapis.com/v1/accounts:lookup?key=${firebaseApiKey}`, {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ idToken: result.idToken })
    });
    const account = await accountResponse.json();
    const user = account.users?.[0];
    if (!accountResponse.ok || !user || user.emailVerified !== true) {
      throw new Error('Verifica el correo de tu cuenta antes de enviar solicitudes.');
    }
    state.token = result.idToken;
    state.email = user.email;
    $('password').value = '';
    $('signed-in').textContent = `Sesión iniciada: ${state.email}`;
    show($('auth-panel'), false); show($('account-panel'), true);
    status('Sesión verificada. Si necesitas pagar por transferencia, solicita primero los datos bancarios oficiales.');
  };
  function normalizarTelefonoWhatsApp(telefono) {
    var digits = String(telefono).replace(/\D/g, '');
    if (/^(809|829|849)\d{7}$/.test(digits)) return '1' + digits;
    if (/^1(809|829|849)\d{7}$/.test(digits)) return digits;
    return null;
  }
  const renderAdmin = async () => {
    try {
      const [requests, report] = await Promise.all([request('/api/admin/transferencias'), request('/api/admin/licencias')]);
      $('requests').replaceChildren();
      if (!requests.length) $('requests').textContent = 'No hay solicitudes pendientes.';
      for (const item of requests) {
        const row = document.createElement('article'); row.className = 'request';
        const details = document.createElement('p');
        details.textContent = `${item.nombreCompleto} · ${item.correo} · Cédula ${item.cedula} · ${item.telefono} · Confirmación ${item.numeroConfirmacion} · Plan ${item.tipoPlan}, ${item.duracionMeses} meses`;
        const approve = document.createElement('button'); approve.textContent = 'Confirmé el pago: activar'; approve.addEventListener('click', () => resolve(item.id, true));
        const reject = document.createElement('button'); reject.className = 'secondary'; reject.textContent = 'Rechazar'; reject.addEventListener('click', () => resolve(item.id, false));
        row.append(details, approve, reject); $('requests').append(row);
      }
      for (const [key, values] of Object.entries({ active: report.vigentes, expiring: report.porVencer, expired: report.vencidas })) {
        const list = $(key); list.replaceChildren();
        if (!values.length) list.textContent = 'Ninguna licencia.';
        for (const item of values) {
          const row = document.createElement('p');
          row.textContent = `${item.correo} · ${item.tipoPlan || 'Plan pendiente de asignar'} · vence ${new Date(item.vencimiento).toLocaleDateString('es-DO')}`;
          const whatsappPhone = normalizarTelefonoWhatsApp(item.telefono);
          if (key === 'expiring' && whatsappPhone) {
            const link = document.createElement('a');
            link.href = `https://wa.me/${whatsappPhone}?text=${encodeURIComponent('Tu licencia de PonceanoFacturador vence pronto. Contáctanos para renovarla.')}`;
            link.target = '_blank'; link.rel = 'noopener noreferrer'; link.textContent = ' Preparar WhatsApp'; row.append(link);
          }
          list.append(row);
        }
      }
      show($('admin-panel'), true);
    } catch (error) {
      if (error.message.includes('HTTP 403')) { show($('admin-panel'), false); return; }
      status(`No se pudo cargar el panel administrativo: ${error.message}`, true);
    }
  };
  const resolve = async (id, approve) => {
    if (!confirm(approve ? '¿Confirmaste el pago en la cuenta bancaria? Esta acción activará la licencia.' : '¿Deseas rechazar esta solicitud?')) return;
    try {
      await request(`/api/admin/transferencias/${encodeURIComponent(id)}/resolver`, { method: 'POST', body: JSON.stringify({ aprobar: approve }) });
      status(approve ? 'Pago confirmado y licencia activada.' : 'Solicitud rechazada.');
      await renderAdmin();
    } catch (error) { status(`No se pudo resolver la solicitud: ${error.message}`, true); }
  };

  $('login-form').addEventListener('submit', async event => {
    event.preventDefault();
    try {
      await firebaseSignIn($('email').value.trim(), $('password').value);
      await renderAdmin();
    } catch (error) { status(error.message, true); }
  });
  $('logout').addEventListener('click', () => {
    state.token = null; state.email = null; show($('account-panel'), false); show($('auth-panel'), true); show($('admin-panel'), false);
    $('login-form').reset(); status('Sesión cerrada.');
  });
  $('transfer-form').addEventListener('submit', async event => {
    event.preventDefault();
    if (!$('confirmation').value.trim()) { status('El número de confirmación bancaria es obligatorio.', true); return; }
    try {
      const result = await request('/api/pagos/transferencia', { method: 'POST', body: JSON.stringify({
        nombreCompleto: $('name').value.trim(), cedula: $('cedula').value.trim(), telefono: $('phone').value.trim(),
        numeroConfirmacion: $('confirmation').value.trim(), tipoPlan: $('plan').value, duracionMeses: Number($('duration').value)
      }) });
      status(`Solicitud recibida (${result.id}). Queda pendiente hasta que el administrador confirme el depósito.`);
      $('transfer-form').reset();
    } catch (error) { status(`No se pudo enviar la solicitud: ${error.message}`, true); }
  });
  $('refresh-admin').addEventListener('click', renderAdmin);
})();
