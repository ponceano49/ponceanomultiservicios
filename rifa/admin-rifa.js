(() => {
  const $ = (id) => document.getElementById(id);
  let client;
  let settings;
  const setStatus = (message, kind = '') => { const el = $('admin-status'); el.textContent = message; el.className = `notice status-line${kind ? ` notice-${kind}` : ''}`; };
  const escapeCsv = (value) => {
    const text = String(value ?? '');
    const safe = /^[\t\r ]*[=+\-@]/.test(text) ? `'${text}` : text;
    return `"${safe.replaceAll('"', '""')}"`;
  };
  const toLocalInput = (value) => {
    if (!value) return '';
    const date = new Date(value);
    const local = new Date(date.getTime() - date.getTimezoneOffset() * 60000);
    return local.toISOString().slice(0, 16);
  };
  const dateToIso = (value) => value ? new Date(value).toISOString() : null;
  const rpc = async (name, args = {}) => { const { data, error } = await client.rpc(name, args); if (error) throw error; return data; };
  async function connect() {
    const response = await fetch('runtime-config.json', { cache: 'no-store' });
    if (!response.ok) throw new Error('Configura runtime-config.json con los datos públicos de Supabase.');
    const config = await response.json();
    if (!/^https:\/\/[a-z0-9-]+\.supabase\.co$/i.test(config.supabaseUrl || '') || !String(config.supabaseAnonKey || '').startsWith('sb_publishable_')) throw new Error('Configuración de Supabase inválida. Nunca uses service_role en el navegador.');
    if (!window.supabase?.createClient) throw new Error('No se pudo cargar Supabase JS.');
    client = window.supabase.createClient(config.supabaseUrl, config.supabaseAnonKey);
  }
  async function checkAdmin() {
    const { data: sessionData, error: sessionError } = await client.auth.getSession();
    if (sessionError) throw sessionError;
    if (!sessionData.session) { location.replace('rifa.html'); return false; }
    const { data: userData, error: userError } = await client.auth.getUser();
    if (userError) throw userError;
    if (!userData.user) { location.replace('rifa.html'); return false; }
    const { data, error } = await client.from('rifa_admins').select('user_id').eq('user_id', userData.user.id).maybeSingle();
    if (error) throw error;
    if (!data) {
      const { error: signOutError } = await client.auth.signOut();
      if (signOutError) throw signOutError;
      location.replace('rifa.html'); return false;
    }
    await loadDashboard();
    $('admin-app').classList.remove('hidden');
    return true;
  }
  function fillSettings(row) {
    settings = row;
    $('description').value = row.vehicle_description || '';
    $('unit-price').value = row.unit_price;
    $('currency').value = row.currency;
    $('total-tickets').value = row.total_tickets;
    $('minimum-percent').value = row.minimum_percent;
    $('sales-deadline').value = toLocalInput(row.sales_deadline);
    $('draw-date').value = toLocalInput(row.draw_date);
    $('transfer-hours').value = row.transfer_hold_hours;
    $('bank-name').value = row.bank_name || '';
    $('account-type').value = row.account_type || '';
    $('account-number').value = row.account_number || '';
    $('account-holder').value = row.account_holder || '';
    $('whatsapp').value = row.whatsapp || '';
    $('contact-email').value = row.contact_email || '';
    $('timezone').value = row.timezone || 'America/Santo_Domingo';
    $('raffle-active').checked = row.raffle_status === 'active';
  }
  async function loadDashboard() {
    const { data: row, error } = await client.from('rifa_settings').select('*').eq('id', true).single();
    if (error) throw error;
    fillSettings(row);
    await Promise.all([loadPhotos(), loadPending(), loadConfirmed(), loadDraw()]);
    setStatus('Sesión de administrador activa.', 'success');
  }
  async function loadPhotos() {
    const { data, error } = await client.from('rifa_photos').select('*').order('display_order').order('created_at');
    if (error) throw error;
    const root = $('admin-gallery'); root.replaceChildren();
    for (let i = 0; i < data.length; i++) {
      const photo = data[i]; const url = client.storage.from('rifa-photos').getPublicUrl(photo.object_path).data.publicUrl;
      const row = document.createElement('div'); row.className = 'admin-photo';
      const image = document.createElement('img'); image.src = url; image.alt = photo.title;
      const title = document.createElement('span'); title.textContent = photo.title; title.style.flex = '1';
      const up = document.createElement('button'); up.type = 'button'; up.className = 'button-secondary'; up.textContent = '↑'; up.disabled = i === 0; up.setAttribute('aria-label', 'Mover arriba');
      up.addEventListener('click', () => handle(() => movePhoto(data, i, -1)));
      const down = document.createElement('button'); down.type = 'button'; down.className = 'button-secondary'; down.textContent = '↓'; down.disabled = i === data.length - 1; down.setAttribute('aria-label', 'Mover abajo');
      down.addEventListener('click', () => handle(() => movePhoto(data, i, 1)));
      const replace = document.createElement('button'); replace.type = 'button'; replace.className = 'button-secondary'; replace.textContent = 'Cambiar foto';
      const fileInput = document.createElement('input'); fileInput.type = 'file'; fileInput.accept = 'image/jpeg,image/png,image/webp'; fileInput.hidden = true;
      replace.addEventListener('click', () => fileInput.click());
      fileInput.addEventListener('change', () => handle(async () => { if (fileInput.files[0]) await replacePhoto(photo, fileInput.files[0]); }));
      const remove = document.createElement('button'); remove.type = 'button'; remove.className = 'button-danger'; remove.textContent = 'Eliminar';
      remove.addEventListener('click', () => handle(() => deletePhoto(photo)));
      row.append(image, title, up, down, replace, fileInput, remove); root.append(row);
    }
  }
  async function movePhoto(photos, index, offset) {
    const reordered = [...photos]; [reordered[index], reordered[index + offset]] = [reordered[index + offset], reordered[index]];
    for (let i = 0; i < reordered.length; i++) {
      const { error } = await client.from('rifa_photos').update({ display_order: i }).eq('id', reordered[i].id);
      if (error) throw error;
    }
    await loadPhotos();
  }
  async function deletePhoto(photo) {
    if (!confirm(`¿Eliminar la foto «${photo.title}»?`)) return;
    const { error: storageError } = await client.storage.from('rifa-photos').remove([photo.object_path]);
    if (storageError) throw storageError;
    const { error } = await client.from('rifa_photos').delete().eq('id', photo.id);
    if (error) throw error;
    await loadPhotos(); setStatus('Foto eliminada.', 'success');
  }
  async function loadPending() {
    const { data, error } = await client.from('rifa_reservations')
      .select('id,payment_method,paypal_order_id,expires_at,created_at,participant:rifa_participants(full_name,phone,email),tickets:rifa_tickets(ticket_number)')
      .eq('status', 'pending').order('created_at');
    if (error) throw error;
    const body = $('pending-list'); body.replaceChildren();
    for (const reservation of data || []) {
      const tr = document.createElement('tr'); const participant = reservation.participant || {};
      const values = [reservation.payment_method === 'transfer' ? 'Transferencia' : `PayPal · ${reservation.paypal_order_id || 'orden en preparación'}`, participant.full_name, `${participant.phone || ''}${participant.email ? ` · ${participant.email}` : ''}`, (reservation.tickets || []).map(x => x.ticket_number).sort((a,b)=>a-b).join(', '), new Date(reservation.expires_at).toLocaleString('es-DO', { timeZone: settings.timezone })];
      for (const value of values) { const td = document.createElement('td'); td.textContent = String(value || '—'); tr.append(td); }
      const actions = document.createElement('td');
      const confirmButton = document.createElement('button'); confirmButton.type = 'button'; confirmButton.className = 'button-primary'; confirmButton.textContent = 'Confirmar transferencia'; confirmButton.disabled = reservation.payment_method !== 'transfer'; confirmButton.classList.toggle('hidden', reservation.payment_method !== 'transfer');
      confirmButton.addEventListener('click', () => handle(async () => { if (!confirm('¿Confirmaste el pago en la cuenta bancaria?')) return; await rpc('admin_confirm_rifa_transfer', { p_reservation_id: reservation.id }); await loadDashboard(); setStatus('Transferencia confirmada; los boletos ya participan.', 'success'); }));
      const verifyButton = document.createElement('button'); verifyButton.type = 'button'; verifyButton.className = 'button-secondary'; verifyButton.textContent = 'Verificar con PayPal'; verifyButton.classList.toggle('hidden', reservation.payment_method !== 'paypal');
      verifyButton.addEventListener('click', () => handle(async () => {
        const { data: result, error: verifyError } = await client.functions.invoke('paypal-checkout', { body: { action: 'verify-order', reservationId: reservation.id } });
        if (verifyError) throw verifyError;
        if (result?.confirmed) { await loadDashboard(); setStatus('PayPal confirmó el pago; los boletos quedaron asegurados.', 'success'); }
        else setStatus(`PayPal todavía no confirma el pago (estado: ${result?.status || 'desconocido'}). Verifica en PayPal antes de liberar.`, 'warning');
      }));
      const releaseButton = document.createElement('button'); releaseButton.type = 'button'; releaseButton.className = 'button-danger'; releaseButton.textContent = 'Liberar números';
      releaseButton.addEventListener('click', () => handle(async () => { if (!confirm('Confirma primero en tu banco o PayPal que esta reserva no fue pagada. ¿Liberar los números?')) return; await rpc('admin_release_rifa_reservation', { p_reservation_id: reservation.id }); await loadDashboard(); setStatus('Reserva liberada.', 'success'); }));
      actions.append(confirmButton, verifyButton, document.createTextNode(' '), releaseButton); tr.append(actions); body.append(tr);
    }
    if (!data?.length) { const tr = document.createElement('tr'); const td = document.createElement('td'); td.colSpan = 6; td.textContent = 'No hay reservas pendientes.'; tr.append(td); body.append(tr); }
  }
  async function loadConfirmed() {
    const { data, error } = await client.from('rifa_reservations')
      .select('id,participant:rifa_participants(full_name,identity_number,phone,email),tickets:rifa_tickets(ticket_number)')
      .eq('status', 'confirmed').order('confirmed_at');
    if (error) throw error;
    const body = $('confirmed-list'); body.replaceChildren();
    for (const reservation of data || []) {
      const p = reservation.participant || {}; const tr = document.createElement('tr');
      const values = [p.full_name, p.identity_number, p.phone, p.email, (reservation.tickets || []).map(x => x.ticket_number).sort((a,b)=>a-b).join(', ')];
      for (const value of values) { const td = document.createElement('td'); td.textContent = value || '—'; tr.append(td); }
      body.append(tr);
    }
  }
  async function loadDraw() {
    const { data, error } = await client.from('rifa_draws').select('ticket_number,drawn_at,participant_count,confirmed_ticket_count,participant:rifa_participants(full_name)').eq('id', true).maybeSingle();
    if (error) throw error;
    if (data) {
      $('draw-button').disabled = true; $('draw-result').classList.remove('hidden');
      $('draw-result').textContent = `Sorteo publicado: número ${data.ticket_number} · ${data.participant?.full_name || 'Ganador'} · ${new Date(data.drawn_at).toLocaleString('es-DO', { timeZone: settings.timezone })}`;
    }
  }
  async function saveSettings(event) {
    event.preventDefault();
    const status = $('raffle-active').checked ? 'active' : (settings.raffle_status === 'setup' ? 'setup' : 'closed');
    const values = {
      raffle_status: status, vehicle_description: $('description').value.trim(), unit_price: Number($('unit-price').value), currency: $('currency').value,
      total_tickets: Number($('total-tickets').value), minimum_percent: Number($('minimum-percent').value),
      sales_deadline: dateToIso($('sales-deadline').value), draw_date: dateToIso($('draw-date').value), transfer_hold_hours: Number($('transfer-hours').value),
      bank_name: $('bank-name').value.trim(), account_type: $('account-type').value.trim(), account_number: $('account-number').value.trim(), account_holder: $('account-holder').value.trim(),
      whatsapp: $('whatsapp').value.trim(), contact_email: $('contact-email').value.trim(), timezone: $('timezone').value.trim()
    };
    if (!values.sales_deadline || !values.draw_date || values.unit_price <= 0 || !Number.isInteger(values.total_tickets) || !Number.isInteger(values.minimum_percent)) throw new Error('Completa precio, total, porcentaje y fechas válidas.');
    await rpc('admin_save_rifa_settings', { p_values: values });
    await loadDashboard(); setStatus('Configuración guardada.', 'success');
  }
  async function extendDeadline() {
    const value = $('extended-deadline').value;
    if (!value) throw new Error('Selecciona una nueva fecha límite.');
    await rpc('admin_extend_rifa_deadline', { p_new_deadline: dateToIso(value) });
    await loadDashboard(); setStatus('Fecha límite extendida y aviso público actualizado.', 'success');
  }
  async function storePhoto(file) {
    if (file.size > 5 * 1024 * 1024 || !['image/jpeg','image/png','image/webp'].includes(file.type)) throw new Error('Usa JPG, PNG o WebP de hasta 5 MB.');
    const path = `${crypto.randomUUID()}.${file.type === 'image/jpeg' ? 'jpg' : file.type.split('/')[1]}`;
    const { error } = await client.storage.from('rifa-photos').upload(path, file, { upsert: false, contentType: file.type });
    if (error) throw error;
    return path;
  }
  async function removeStoredPhoto(path) {
    const { error } = await client.storage.from('rifa-photos').remove([path]);
    if (error) throw error;
  }
  async function uploadPhoto(event) {
    event.preventDefault(); const file = $('photo-file').files[0]; const title = $('photo-title').value.trim();
    if (!file || !title) throw new Error('Selecciona una foto y escribe su título.');
    const path = await storePhoto(file);
    const { error } = await client.from('rifa_photos').insert({ title, object_path: path, display_order: 2147483647 });
    if (error) {
      try { await removeStoredPhoto(path); } catch (cleanupError) { console.error('No se pudo borrar la foto subida', cleanupError); throw new Error('No se pudo guardar la foto ni limpiar el archivo subido; revisa el almacenamiento.'); }
      throw error;
    }
    $('photo-form').reset(); await loadPhotos(); setStatus('Foto agregada a la galería.', 'success');
  }
  async function replacePhoto(photo, file) {
    const path = await storePhoto(file);
    const { data, error } = await client.from('rifa_photos').update({ object_path: path }).eq('id', photo.id).eq('object_path', photo.object_path).select('id').maybeSingle();
    if (error || !data) {
      try { await removeStoredPhoto(path); } catch (cleanupError) { console.error('No se pudo borrar la foto subida', cleanupError); throw new Error('No se pudo cambiar la foto ni limpiar el archivo subido; revisa el almacenamiento.'); }
      throw error || new Error('La foto fue modificada por otro administrador. Actualiza la página.');
    }
    try { await removeStoredPhoto(photo.object_path); }
    catch (error) { console.error('No se pudo borrar la foto anterior', error); await loadPhotos(); throw new Error('La foto se cambió, pero no se pudo borrar el archivo anterior del almacenamiento.'); }
    await loadPhotos(); setStatus('Foto cambiada correctamente.', 'success');
  }
  async function exportCsv() {
    const { data, error } = await client.from('rifa_reservations')
      .select('id,confirmed_at,participant:rifa_participants(full_name,identity_number,address,country,phone,secondary_phone,email),tickets:rifa_tickets(ticket_number)')
      .eq('status', 'confirmed').order('confirmed_at');
    if (error) throw error;
    const rows = [['Nombre','Cédula','Dirección','País','Teléfono','Teléfono secundario','Correo','Números','Confirmado']];
    for (const r of data || []) { const p = r.participant || {}; rows.push([p.full_name,p.identity_number,p.address,p.country,p.phone,p.secondary_phone,p.email,(r.tickets || []).map(x=>x.ticket_number).sort((a,b)=>a-b).join(' '),r.confirmed_at]); }
    const csv = '\ufeff' + rows.map(row => row.map(escapeCsv).join(',')).join('\r\n');
    const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    const link = document.createElement('a'); link.href = url; link.download = 'participantes-rifa-confirmados.csv'; link.click(); URL.revokeObjectURL(url);
  }
  async function performDraw() {
    if (!confirm('¿Realizar y publicar el sorteo? El resultado será permanente.')) return;
    const result = await rpc('admin_perform_rifa_draw');
    $('draw-button').disabled = true; $('draw-result').classList.remove('hidden');
    $('draw-result').textContent = `Número ganador: ${result.winner.ticket_number} · ${result.winner.winner_name} · ${new Date(result.winner.drawn_at).toLocaleString('es-DO', { timeZone: settings.timezone })}`;
    await loadDashboard(); setStatus('Sorteo realizado y publicado. La venta quedó cerrada.', 'success');
  }
  async function handle(action) { try { await action(); } catch (error) { console.error('Admin action failed', error); setStatus(error.message || 'La operación no se pudo completar.', 'error'); } }
  document.addEventListener('DOMContentLoaded', async () => {
    $('settings-form').addEventListener('submit', event => { event.preventDefault(); handle(() => saveSettings(event)); });
    $('extend-button').addEventListener('click', () => handle(extendDeadline));
    $('photo-form').addEventListener('submit', event => { event.preventDefault(); handle(() => uploadPhoto(event)); });
    $('logout-button').addEventListener('click', () => handle(async () => { const { error } = await client.auth.signOut(); if (error) throw error; location.replace('rifa.html'); }));
    $('export-button').addEventListener('click', () => handle(exportCsv));
    $('draw-button').addEventListener('click', () => handle(performDraw));
    $('cancel-button').addEventListener('click', () => handle(async () => {
      if (!confirm('¿Cancelar definitivamente? Se liberarán reservas pendientes; no se reembolsará automáticamente ningún pago PayPal ya capturado.')) return;
      await rpc('admin_cancel_rifa');
      await loadDashboard();
      setStatus('Rifa cancelada definitivamente. Gestiona manualmente cualquier reembolso aplicable.', 'warning');
    }));
    try { await connect(); await checkAdmin(); }
    catch (error) { console.error('Admin initialization failed', error); setStatus(error.message || 'No se pudo inicializar la administración.', 'error'); }
  });
})();
