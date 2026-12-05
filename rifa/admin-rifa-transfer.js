(() => {
  const $ = id => document.getElementById(id);
  let client;
  const setStatus = (message, kind = '') => {
    const el = $('admin-status');
    el.textContent = message;
    el.className = `notice status-line${kind ? ` notice-${kind}` : ''}`;
  };
  const rpc = async (name, args = {}) => {
    const { data, error } = await client.rpc(name, args);
    if (error) throw error;
    return data;
  };
  const localDate = value => {
    if (!value) return '';
    const d = new Date(value);
    return Number.isNaN(d.valueOf()) ? '' : new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
  };
  const isoDate = value => value ? new Date(value).toISOString() : null;
  const safeCell = value => String(value ?? '');
  const escapeCsv = value => {
    const text = safeCell(value);
    return `"${(/^[\t\r ]*[=+\-@]/.test(text) ? `'${text}` : text).replaceAll('"', '""')}"`;
  };

  async function connect() {
    const response = await fetch('runtime-config.json', { cache: 'no-store' });
    if (!response.ok) throw new Error('No se encontró la configuración pública de Supabase.');
    const config = await response.json();
    if (!/^https:\/\/[a-z0-9-]+\.supabase\.co$/i.test(config.supabaseUrl || '') || !String(config.supabaseAnonKey || '').startsWith('sb_publishable_')) {
      throw new Error('Configuración pública inválida. Nunca uses service_role en el navegador.');
    }
    if (!window.supabase?.createClient) throw new Error('No se pudo cargar Supabase JS.');
    client = window.supabase.createClient(config.supabaseUrl, config.supabaseAnonKey);
  }

  async function authorize() {
    const { data: sessionData, error: sessionError } = await client.auth.getSession();
    if (sessionError) throw sessionError;
    if (!sessionData.session) { location.replace('rifa.html'); return false; }
    const { data: userData, error: userError } = await client.auth.getUser();
    if (userError) throw userError;
    if (!userData.user) { location.replace('rifa.html'); return false; }
    const { data: isAdmin, error: adminError } = await client.rpc('rifa_es_admin');
    if (adminError) throw adminError;
    if (isAdmin !== true) {
      const { error: signOutError } = await client.auth.signOut();
      if (signOutError) throw signOutError;
      location.replace('rifa.html');
      return false;
    }
    $('admin-app').classList.remove('hidden');
    return true;
  }

  function fillSettings(row) {
    $('published').checked = row.is_published;
    $('ticket-price').value = row.ticket_price;
    $('currency').value = row.currency;
    $('total-tickets').value = row.total_tickets;
    $('draw-date').value = localDate(row.draw_date);
    $('bank-name').value = row.bank_name || '';
    $('account-type').value = row.account_type || '';
    $('account-number').value = row.account_number || '';
    $('account-holder').value = row.account_holder || '';
    $('whatsapp').value = row.whatsapp || '';
    $('contact-email').value = row.contact_email || '';
  }

  async function loadParticipants() {
    const rows = await rpc('rifa_admin_list_tickets');
    const body = $('participant-list'); body.replaceChildren();
    for (const row of rows || []) {
      const tr = document.createElement('tr');
      for (const value of [row.numero_boleto, row.estado, row.metodo_pago, row.nombre_completo, row.cedula, row.direccion, row.pais, row.telefono_principal, row.telefono_secundario, row.correo, new Date(row.created_at).toLocaleString('es-DO', { timeZone: 'America/Santo_Domingo' })]) {
        const td = document.createElement('td'); td.textContent = safeCell(value || '—'); tr.append(td);
      }
      const actions = document.createElement('td');
      if (row.estado === 'reservado') {
        const confirm = document.createElement('button'); confirm.type = 'button'; confirm.className = 'button-primary'; confirm.textContent = 'Confirmar transferencia';
        confirm.addEventListener('click', () => handle(async () => {
          if (!window.confirm(`¿Ya verificaste el depósito del boleto ${row.numero_boleto}?`)) return;
          await rpc('rifa_admin_confirm_transfer', { p_boleto_id: row.boleto_id });
          await refresh(); setStatus(`Boleto ${row.numero_boleto} confirmado.`, 'success');
        }));
        const release = document.createElement('button'); release.type = 'button'; release.className = 'button-danger'; release.textContent = 'Liberar';
        release.addEventListener('click', () => handle(async () => {
          if (!window.confirm(`¿Cancelar la reserva ${row.numero_boleto}? Verifica primero que no haya pagado.`)) return;
          await rpc('rifa_admin_cancel_ticket', { p_boleto_id: row.boleto_id });
          await refresh(); setStatus(`Reserva ${row.numero_boleto} cancelada y número liberado.`, 'success');
        }));
        actions.append(confirm, document.createTextNode(' '), release);
      } else actions.textContent = '—';
      tr.append(actions); body.append(tr);
    }
    if (!rows?.length) {
      const tr = document.createElement('tr'); const td = document.createElement('td');
      td.colSpan = 12; td.textContent = 'Todavía no hay reservas.'; tr.append(td); body.append(tr);
    }
    $('participant-count').textContent = `${rows?.length || 0} boletos registrados`;
  }

  async function refresh() {
    const settings = await rpc('rifa_admin_get_settings');
    fillSettings(settings);
    await loadParticipants();
  }

  async function saveSettings(event) {
    event.preventDefault();
    const args = {
      p_is_published: $('published').checked,
      p_ticket_price: Number($('ticket-price').value),
      p_currency: $('currency').value,
      p_total_tickets: Number($('total-tickets').value),
      p_draw_date: isoDate($('draw-date').value),
      p_bank_name: $('bank-name').value.trim(),
      p_account_type: $('account-type').value.trim(),
      p_account_number: $('account-number').value.trim(),
      p_account_holder: $('account-holder').value.trim(),
      p_whatsapp: $('whatsapp').value.trim(),
      p_contact_email: $('contact-email').value.trim()
    };
    if (!Number.isFinite(args.p_ticket_price) || args.p_ticket_price < 0 || !Number.isInteger(args.p_total_tickets) || args.p_total_tickets < 1) {
      throw new Error('Revisa el precio y la cantidad total de boletos.');
    }
    await rpc('rifa_admin_save_settings', args);
    await refresh();
    setStatus(args.p_is_published ? 'Configuración guardada; la rifa está publicada.' : 'Configuración guardada; la rifa permanece cerrada.', 'success');
  }

  function exportCsv() {
    const rows = [...$('participant-list').querySelectorAll('tr')].map(tr => [...tr.querySelectorAll('td')].slice(0, 11).map(td => td.textContent));
    const header = ['Boleto', 'Estado', 'Pago', 'Nombre', 'Cédula', 'Dirección', 'País', 'Teléfono', 'Teléfono secundario', 'Correo', 'Fecha'];
    const csv = '\ufeff' + [header, ...rows].map(row => row.map(escapeCsv).join(',')).join('\r\n');
    const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    const link = document.createElement('a'); link.href = url; link.download = 'rifa-compradores.csv'; link.click(); URL.revokeObjectURL(url);
  }

  async function handle(action) {
    try { await action(); }
    catch (error) { console.error('Falló la operación de administración', error); setStatus(error.message || 'No se pudo completar la operación.', 'error'); }
  }

  document.addEventListener('DOMContentLoaded', async () => {
    $('settings-form').addEventListener('submit', event => handle(() => saveSettings(event)));
    $('refresh-button').addEventListener('click', () => handle(async () => { await refresh(); setStatus('Lista actualizada.', 'success'); }));
    $('export-button').addEventListener('click', exportCsv);
    $('logout-button').addEventListener('click', () => handle(async () => {
      const { error } = await client.auth.signOut(); if (error) throw error; location.replace('rifa.html');
    }));
    try {
      await connect();
      if (await authorize()) { await refresh(); setStatus('Sesión de administrador activa.', 'success'); }
    } catch (error) { console.error('No se pudo iniciar el panel', error); setStatus(error.message || 'No se pudo iniciar el panel.', 'error'); }
  });
})();
