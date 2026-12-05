(() => {
  const $ = id => document.getElementById(id);
  const state = { client: null, config: null, info: null, page: 1, pageSize: 200, selected: new Set(), busy: false };
  const setStatus = (message, kind = '') => {
    const el = $('status');
    el.textContent = message;
    el.className = `notice status-line${kind ? ` notice-${kind}` : ''}`;
  };
  const rpc = async (name, args = {}) => {
    const { data, error } = await state.client.rpc(name, args);
    if (error) throw error;
    return data;
  };
  const money = (amount, currency) => new Intl.NumberFormat('es-DO', { style: 'currency', currency: currency || 'DOP' }).format(Number(amount || 0));
  const date = value => {
    if (!value) return 'Por anunciar';
    const parsed = new Date(value);
    return Number.isNaN(parsed.valueOf()) ? 'Por anunciar' : new Intl.DateTimeFormat('es-DO', { dateStyle: 'long', timeStyle: 'short', timeZone: 'America/Santo_Domingo' }).format(parsed);
  };
  const addDetail = (root, label, value) => {
    const p = document.createElement('p');
    const strong = document.createElement('strong');
    strong.textContent = `${label}: `;
    p.append(strong, document.createTextNode(String(value || 'Pendiente de configurar')));
    root.append(p);
  };

  async function connect() {
    const response = await fetch('runtime-config.json', { cache: 'no-store' });
    if (!response.ok) throw new Error('No se encontró runtime-config.json con la configuración pública de Supabase.');
    const config = await response.json();
    if (!/^https:\/\/[a-z0-9-]+\.supabase\.co$/i.test(config.supabaseUrl || '') || !String(config.supabaseAnonKey || '').startsWith('sb_publishable_')) {
      throw new Error('La configuración pública de Supabase no es válida. Nunca pongas claves secretas en el sitio.');
    }
    if (!window.supabase?.createClient) throw new Error('No se pudo cargar el cliente de Supabase.');
    state.config = config;
    state.client = window.supabase.createClient(config.supabaseUrl, config.supabaseAnonKey, { auth: { persistSession: false, autoRefreshToken: false } });
  }

  async function loadInfo() {
    const info = await rpc('rifa_public_info');
    state.info = info;
    const details = $('raffle-details');
    details.replaceChildren();
    addDetail(details, 'Precio por boleto', info.ticket_price == null ? 'Pendiente de configurar' : money(info.ticket_price, info.currency));
    addDetail(details, 'Cantidad total de boletos', info.is_published ? info.total_tickets : 'Pendiente de configurar');
    addDetail(details, 'Fecha del sorteo', date(info.draw_date));
    addDetail(details, 'Banco', info.bank_name);
    addDetail(details, 'Tipo de cuenta', info.account_type);
    addDetail(details, 'Número de cuenta', info.account_number);
    addDetail(details, 'Titular', info.account_holder);
    addDetail(details, 'WhatsApp', info.whatsapp);
    addDetail(details, 'Correo de contacto', info.contact_email);
    $('progress-copy').textContent = `Boletos pagados: ${info.sold} de ${info.total_tickets}`;
    const available = Math.max(0, Number(info.total_tickets) - Number(info.sold) - Number(info.reserved));
    $('availability-copy').textContent = `Disponibles: ${available} · Reservados pendientes de confirmación: ${info.reserved}`;
    const pct = info.total_tickets ? Math.min(100, Math.floor(info.sold * 100 / info.total_tickets)) : 0;
    $('progress-value').style.width = `${pct}%`;
    $('progress-value').parentElement.setAttribute('aria-valuenow', String(pct));
    const open = info.is_published === true;
    $('registration-section').classList.toggle('hidden', !open);
    if (!open) setStatus('La rifa aún no está publicada. Vuelve pronto.', 'warning');
    else setStatus('Rifa abierta. Elige tus números y realiza la transferencia; el administrador confirmará el pago.', 'success');
    if (info.whatsapp || info.contact_email) {
      const footer = $('contact-footer');
      footer.replaceChildren(document.createTextNode('Ponceano Multiservicios · '));
      if (info.whatsapp) {
        const wa = document.createElement('a');
        wa.href = `https://wa.me/${encodeURIComponent(info.whatsapp.replace(/\D/g, ''))}`;
        wa.target = '_blank'; wa.rel = 'noopener noreferrer'; wa.textContent = 'WhatsApp'; footer.append(wa);
      }
      if (info.contact_email) {
        const email = document.createElement('a'); email.href = `mailto:${encodeURIComponent(info.contact_email)}`;
        email.textContent = ' · Correo'; footer.append(email);
      }
    }
  }

  async function loadGallery() {
    const root = $('gallery');
    const { data, error } = await state.client.from('fotos_vehiculo').select('id,descripcion,url_foto').order('created_at');
    if (error) {
      root.textContent = 'La galería de fotos no está disponible en este momento.';
      console.error('No se pudo consultar fotos_vehiculo', error);
      return;
    }
    root.replaceChildren();
    if (!data?.length) { root.textContent = 'Las fotos del vehículo se publicarán aquí.'; return; }
    for (const photo of data) {
      let imageUrl;
      try { imageUrl = new URL(photo.url_foto); }
      catch { console.warn('Se omitió una URL de foto inválida.'); continue; }
      if (!['https:', 'http:'].includes(imageUrl.protocol)) continue;
      const figure = document.createElement('figure');
      const image = document.createElement('img'); image.src = imageUrl.href; image.alt = photo.descripcion || 'Vehículo de la rifa'; image.loading = 'lazy';
      const caption = document.createElement('figcaption'); caption.textContent = photo.descripcion || 'Vehículo';
      figure.append(image, caption); root.append(figure);
    }
    if (!root.childElementCount) root.textContent = 'No hay fotos disponibles.';
  }

  async function loadTicketPage() {
    if (!state.info?.is_published || $('manual-panel').classList.contains('hidden')) return;
    const rows = await rpc('rifa_public_tickets', { p_page: state.page, p_page_size: state.pageSize });
    const grid = $('ticket-grid'); grid.replaceChildren();
    for (const ticket of rows || []) {
      const button = document.createElement('button');
      button.type = 'button'; button.className = `ticket ${ticket.estado}`;
      button.textContent = String(ticket.numero_boleto).padStart(String(state.info.total_tickets).length, '0');
      const free = ticket.estado === 'disponible';
      button.disabled = !free;
      button.setAttribute('aria-label', `Número ${button.textContent}: ${free ? 'disponible' : ticket.estado}`);
      button.classList.toggle('selected', state.selected.has(ticket.numero_boleto));
      button.addEventListener('click', () => {
        if (state.selected.has(ticket.numero_boleto)) state.selected.delete(ticket.numero_boleto);
        else if (state.selected.size < 100) state.selected.add(ticket.numero_boleto);
        else { setStatus('Puedes reservar hasta 100 boletos por operación.', 'warning'); return; }
        button.classList.toggle('selected', state.selected.has(ticket.numero_boleto));
        $('selection-copy').textContent = state.selected.size ? `Seleccionaste: ${[...state.selected].sort((a, b) => a - b).join(', ')}` : 'No has seleccionado números.';
      });
      grid.append(button);
    }
    const pager = $('ticket-pager');
    const pages = Math.max(1, Math.ceil(state.info.total_tickets / state.pageSize));
    $('page-copy').textContent = `Página ${state.page} de ${pages}`;
    $('previous-page').disabled = state.page <= 1;
    $('next-page').disabled = state.page >= pages;
    pager.classList.toggle('hidden', pages <= 1);
  }

  function showReservation(result) {
    const numbers = (result.ticket_numbers || []).join(', ');
    $('reservation-summary').textContent = `Solicitud registrada. Números: ${numbers}. Total: ${money(result.total_amount, state.info.currency)}.`;
    const box = $('payment-panel'); box.replaceChildren();
    const p = document.createElement('p');
    p.textContent = `Realiza la transferencia a ${state.info.bank_name}, cuenta ${state.info.account_number}, titular ${state.info.account_holder}. Envía el comprobante al contacto indicado. Los boletos permanecerán reservados hasta que el administrador confirme o libere la reserva.`;
    box.append(p);
    if (state.info.whatsapp) {
      const link = document.createElement('a');
      link.href = `https://wa.me/${encodeURIComponent(state.info.whatsapp.replace(/\D/g, ''))}?text=${encodeURIComponent(`Hola, realicé una transferencia de la rifa. Mis números son ${numbers}.`)}`;
      link.target = '_blank'; link.rel = 'noopener noreferrer'; link.className = 'button-primary'; link.textContent = 'Enviar comprobante por WhatsApp'; box.append(link);
    }
    if (state.info.contact_email) {
      const link = document.createElement('a');
      link.href = `mailto:${encodeURIComponent(state.info.contact_email)}?subject=${encodeURIComponent('Comprobante de transferencia de la rifa')}&body=${encodeURIComponent(`Mis números son ${numbers}.`)}`;
      link.className = 'button-secondary'; link.textContent = 'Enviar comprobante por correo'; box.append(link);
    }
    $('payment-section').classList.remove('hidden');
    $('payment-section').scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  async function reserve(event) {
    event.preventDefault();
    if (state.busy || !state.info?.is_published) return;
    const form = event.currentTarget;
    if (!form.reportValidity()) return;
    const mode = new FormData(form).get('selectionMode');
    const count = mode === 'manual' ? state.selected.size : Number($('ticket-count').value);
    const numbers = mode === 'manual' ? [...state.selected].sort((a, b) => a - b) : [];
    if (!Number.isInteger(count) || count < 1 || count > 100 || (mode === 'manual' && !numbers.length)) {
      setStatus('Selecciona una cantidad y números válidos.', 'error'); return;
    }
    state.busy = true; $('reserve-button').disabled = true;
    setStatus('Procesando la reserva segura…');
    try {
      const result = await rpc('reservar_boleto', {
        p_nombre_completo: $('full-name').value.trim(), p_cedula: $('identity').value.trim(),
        p_direccion: $('address').value.trim(), p_pais: $('country').value.trim(),
        p_telefono_principal: $('phone').value.trim(), p_telefono_secundario: $('phone-secondary').value.trim(),
        p_correo: $('email').value.trim(), p_modo: mode, p_cantidad: count, p_numeros: numbers
      });
      showReservation(result);
      state.selected.clear(); form.reset(); $('country').value = 'República Dominicana';
      $('selection-copy').textContent = 'No has seleccionado números.';
      $('manual-panel').classList.add('hidden'); $('automatic-panel').classList.remove('hidden');
      try {
        await loadInfo();
        setStatus('Reserva creada. El pago se confirma manualmente después de verificar la transferencia.', 'success');
      } catch (refreshError) {
        console.error('Reserva creada, pero no se pudo actualizar la disponibilidad', refreshError);
        setStatus('Reserva creada. No se pudo actualizar la disponibilidad; conserva tus números y contacta al administrador.', 'warning');
      }
    } catch (error) {
      console.error('Falló la reserva', error);
      const message = error.code ? error.message : 'No se pudo verificar el resultado de la reserva. Consulta al administrador antes de volver a intentarlo.';
      setStatus(message || 'No se pudo completar la reserva.', 'error');
      if (mode === 'manual') await loadTicketPage().catch(loadError => console.error('No se pudo actualizar la cuadrícula', loadError));
    } finally { state.busy = false; $('reserve-button').disabled = false; }
  }

  document.addEventListener('DOMContentLoaded', async () => {
    $('registration-form').addEventListener('submit', reserve);
    $('previous-page').addEventListener('click', async () => { state.page--; await loadTicketPage(); });
    $('next-page').addEventListener('click', async () => { state.page++; await loadTicketPage(); });
    document.querySelectorAll('input[name="selectionMode"]').forEach(radio => radio.addEventListener('change', async () => {
      const manual = document.querySelector('input[name="selectionMode"]:checked').value === 'manual';
      $('manual-panel').classList.toggle('hidden', !manual); $('automatic-panel').classList.toggle('hidden', manual);
      if (manual) { state.page = 1; await loadTicketPage(); }
    }));
    try { await connect(); await loadInfo(); await loadGallery(); setInterval(() => loadInfo().catch(error => console.error('No se pudo actualizar la información de la rifa', error)), 30000); }
    catch (error) { console.error('No se pudo iniciar la página de la rifa', error); setStatus(error.message || 'No se pudo cargar la rifa.', 'error'); $('registration-section').classList.add('hidden'); }
  });
})();
