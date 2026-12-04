(() => {
  const $ = (id) => document.getElementById(id);
  const statusEl = $('status');
  const state = { client: null, config: null, raffle: null, page: 1, pageSize: 250, selected: new Set(), reservation: null, paypalLoading: false };
  const safeText = (value) => String(value ?? '');
  const showStatus = (message, kind = '') => {
    statusEl.textContent = message;
    statusEl.className = `notice status-line${kind ? ` notice-${kind}` : ''}`;
  };
  const formatDate = (value, timezone) => {
    if (!value) return 'Por definir';
    const date = new Date(value);
    if (Number.isNaN(date.valueOf())) return 'Por definir';
    return new Intl.DateTimeFormat('es-DO', { dateStyle: 'long', timeStyle: 'short', timeZone: timezone || 'America/Santo_Domingo' }).format(date);
  };
  const formatMoney = (value, currency) => new Intl.NumberFormat('es-DO', { style: 'currency', currency: currency || 'USD' }).format(Number(value || 0));
  const rpc = async (name, args = {}) => {
    const { data, error } = await state.client.rpc(name, args);
    if (error) throw error;
    return data;
  };
  const setText = (id, value) => { $(id).textContent = safeText(value); };

  async function loadConfig() {
    const response = await fetch('runtime-config.json', { cache: 'no-store', headers: { Accept: 'application/json' } });
    if (!response.ok) throw new Error('Falta configurar runtime-config.json con la URL del proyecto Supabase y su clave publicable.');
    const config = await response.json();
    if (!/^https:\/\/[a-z0-9-]+\.supabase\.co$/i.test(config.supabaseUrl || '') || !String(config.supabaseAnonKey || '').startsWith('sb_publishable_')) {
      throw new Error('La configuración pública de Supabase no es válida. No coloques claves service_role en el sitio.');
    }
    if (!window.supabase?.createClient) throw new Error('No se pudo cargar el cliente de Supabase.');
    state.config = config;
    state.client = window.supabase.createClient(config.supabaseUrl, config.supabaseAnonKey, { auth: { persistSession: false, autoRefreshToken: false } });
  }

  async function loadPublicRaffle() {
    const raffle = await rpc('get_public_rifa');
    state.raffle = raffle;
    setText('progress-copy', `Boletos vendidos: ${raffle.sold} de ${raffle.total_tickets} — ${raffle.sold_percent}% completado`);
    setText('goal-copy', `Meta para confirmar la rifa: ${raffle.minimum_percent}%`);
    const bar = $('progress-value');
    bar.style.width = `${Math.max(0, Math.min(100, Number(raffle.sold_percent || 0)))}%`;
    bar.parentElement.setAttribute('aria-valuenow', String(raffle.sold_percent || 0));
    const details = $('raffle-details');
    details.replaceChildren();
    const entries = [
      ['Descripción del vehículo', raffle.description || 'Detalles por publicar'],
      ['Fecha límite de venta', formatDate(raffle.sales_deadline, raffle.timezone)],
      ['Fecha del sorteo', formatDate(raffle.draw_date, raffle.timezone)],
      ['Precio por boleto', formatMoney(raffle.unit_price, raffle.currency)]
    ];
    for (const [label, value] of entries) {
      const p = document.createElement('p');
      const strong = document.createElement('strong');
      strong.textContent = `${label}: `;
      p.append(strong, document.createTextNode(value));
      details.append(p);
    }
    const deadlineNotice = $('deadline-notice');
    const deadlineMissed = Date.now() >= new Date(raffle.sales_deadline).getTime() && Number(raffle.sold_percent) < Number(raffle.minimum_percent) && raffle.status === 'active';
    deadlineNotice.classList.toggle('hidden', !raffle.deadline_extended && !deadlineMissed);
    if (deadlineMissed && !raffle.deadline_extended) deadlineNotice.textContent = '⚠️ Aún no alcanzamos la meta de ventas. El administrador debe actualizar el plazo; ¡comparte con tus amigos!';
    if (raffle.deadline_extended) deadlineNotice.textContent = `⚠️ Aún no alcanzamos la meta de ventas. Se extiende el plazo hasta el ${formatDate(raffle.sales_deadline, raffle.timezone)}. ¡Comparte con tus amigos!`;
    const winnerBox = $('winner-notice');
    if (raffle.winner) {
      winnerBox.classList.remove('hidden');
      winnerBox.textContent = `🎉 ¡EL NÚMERO GANADOR ES: ${raffle.winner.ticket_number}! ${raffle.winner.winner_name}. Sorteo realizado: ${formatDate(raffle.winner.drawn_at, raffle.timezone)}. ¡LA RIFA HA FINALIZADO! Gracias por participar.`;
      $('registration-section').classList.add('hidden');
    } else if (raffle.status === 'cancelled') {
      winnerBox.classList.remove('hidden');
      winnerBox.textContent = 'La rifa ha sido cancelada por el administrador.';
      $('registration-section').classList.add('hidden');
    } else {
      winnerBox.classList.add('hidden');
      const goalReached = Number(raffle.sold_percent) >= Number(raffle.minimum_percent);
      const deadlinePassed = Date.now() >= new Date(raffle.sales_deadline).getTime();
      const open = raffle.status === 'active' && !raffle.winner && !deadlinePassed;
      $('registration-section').classList.toggle('hidden', !open);
      if (raffle.status === 'setup') showStatus('La rifa todavía está siendo configurada. Vuelve pronto.');
      else if (raffle.status === 'closed') showStatus('Las ventas están cerradas.');
      else if (raffle.status !== 'active') showStatus('Las reservas no están disponibles en este momento.');
      else if (deadlinePassed && goalReached) showStatus('La venta terminó y la meta mínima fue alcanzada.');
      else if (deadlinePassed) showStatus('La fecha límite llegó y la rifa sigue pendiente. Espera a que el administrador publique una extensión.', 'warning');
      else showStatus('Rifa activa. Los boletos se reservan de forma segura al continuar.');
    }
    const photos = await state.client.from('rifa_photos').select('id,title,object_path,display_order').order('display_order').order('created_at');
    if (photos.error) throw photos.error;
    renderGallery(photos.data || []);
    if (raffle.whatsapp || raffle.contact_email) {
      const footer = $('contact-footer');
      footer.replaceChildren(document.createTextNode('Ponceano Multiservicios · '));
      if (raffle.whatsapp) {
        const wa = document.createElement('a');
        wa.href = `https://wa.me/${encodeURIComponent(raffle.whatsapp.replace(/\D/g, ''))}`;
        wa.target = '_blank'; wa.rel = 'noopener noreferrer'; wa.textContent = 'WhatsApp'; footer.append(wa);
      }
      if (raffle.contact_email) {
        const mail = document.createElement('a');
        mail.href = `mailto:${encodeURIComponent(raffle.contact_email)}`; mail.textContent = ' · Correo'; footer.append(mail);
      }
    }
  }

  function renderGallery(photos) {
    const gallery = $('gallery');
    gallery.replaceChildren();
    if (!photos.length) { gallery.textContent = 'Las fotos del vehículo se publicarán aquí.'; return; }
    for (const photo of photos) {
      const { data } = state.client.storage.from('rifa-photos').getPublicUrl(photo.object_path);
      const figure = document.createElement('figure');
      const button = document.createElement('button');
      button.type = 'button'; button.setAttribute('aria-label', `Ampliar foto: ${photo.title}`);
      const image = document.createElement('img'); image.src = data.publicUrl; image.alt = photo.title; image.loading = 'lazy';
      button.append(image);
      button.addEventListener('click', () => { $('lightbox-image').src = data.publicUrl; $('lightbox-image').alt = photo.title; $('lightbox').classList.remove('hidden'); $('lightbox-close').focus(); });
      const caption = document.createElement('figcaption'); caption.textContent = photo.title;
      figure.append(button, caption); gallery.append(figure);
    }
  }

  async function loadTicketPage() {
    if (!state.raffle || $('manual-panel').classList.contains('hidden')) return;
    const { data, error } = await state.client.rpc('get_rifa_ticket_page', { p_page: state.page, p_page_size: state.pageSize });
    if (error) throw error;
    const grid = $('ticket-grid'); grid.replaceChildren();
    for (const ticket of data || []) {
      const button = document.createElement('button');
      button.type = 'button'; button.className = `ticket ${ticket.status}`; button.textContent = String(ticket.ticket_number).padStart(String(state.raffle.total_tickets).length, '0');
      button.disabled = ticket.status !== 'available';
      button.setAttribute('aria-label', `Número ${button.textContent}: ${ticket.status === 'available' ? 'disponible' : ticket.status === 'reserved' ? 'en proceso' : 'confirmado'}`);
      if (state.selected.has(ticket.ticket_number)) button.classList.add('selected');
      button.addEventListener('click', () => {
        if (state.selected.has(ticket.ticket_number)) state.selected.delete(ticket.ticket_number);
        else if (state.selected.size < 100) state.selected.add(ticket.ticket_number);
        else { showStatus('Puedes seleccionar hasta 100 boletos por reserva.', 'warning'); return; }
        button.classList.toggle('selected', state.selected.has(ticket.ticket_number));
        $('selection-copy').textContent = state.selected.size ? `Seleccionaste ${state.selected.size}: ${[...state.selected].sort((a,b)=>a-b).join(', ')}` : 'No has seleccionado números.';
      });
      grid.append(button);
    }
    grid.parentElement.querySelector('.ticket-pager')?.remove();
    const pager = document.createElement('div'); pager.className = 'form-actions ticket-pager';
    const previous = document.createElement('button'); previous.type = 'button'; previous.className = 'button-secondary'; previous.textContent = '← Anterior'; previous.disabled = state.page <= 1;
    previous.addEventListener('click', async () => { state.page--; await loadTicketPage(); });
    const next = document.createElement('button'); next.type = 'button'; next.className = 'button-secondary'; next.textContent = 'Siguiente →'; next.disabled = state.page * state.pageSize >= state.raffle.total_tickets;
    next.addEventListener('click', async () => { state.page++; await loadTicketPage(); });
    const pageText = document.createElement('span'); pageText.className = 'hint'; pageText.textContent = `Página ${state.page} de ${Math.max(1, Math.ceil(state.raffle.total_tickets / state.pageSize))}`;
    pager.append(previous, pageText, next); grid.after(pager);
  }

  function displayReservation(reservation) {
    state.reservation = reservation;
    const section = $('payment-section'); section.classList.remove('hidden'); section.scrollIntoView({ behavior: 'smooth', block: 'start' });
    const summary = $('reservation-summary'); summary.replaceChildren();
    const line = document.createElement('p');
    line.textContent = `Boletos: ${reservation.ticket_numbers.length} · Números: ${reservation.ticket_numbers.join(', ')} · Total: ${formatMoney(reservation.total_amount, reservation.currency)}`;
    const expiry = document.createElement('p'); expiry.className = 'hint'; expiry.textContent = `Reserva vence: ${formatDate(reservation.expires_at, state.raffle.timezone)}.`;
    summary.append(line, expiry);
    const panel = $('payment-panel'); panel.replaceChildren();
    if (reservation.payment_method === 'transfer') {
      const title = document.createElement('h3'); title.textContent = '🏦 Transferencia bancaria — Confirmación manual';
      const info = document.createElement('p');
      info.textContent = `Banco: ${state.raffle.bank_name || 'Pendiente de configurar'} · Tipo: ${state.raffle.account_type || '—'} · Cuenta: ${state.raffle.account_number || '—'} · Titular: ${state.raffle.account_holder || '—'}`;
      const instruction = document.createElement('p'); instruction.textContent = 'Realiza tu transferencia y envíanos el comprobante por WhatsApp o correo. Una vez verificado, te confirmaremos tus números. Los números quedan reservados hasta la fecha indicada arriba.';
      panel.append(title, info, instruction);
      if (state.raffle.whatsapp) {
        const link = document.createElement('a');
        const message = `Hola, hice una transferencia para la rifa. Reserva ${reservation.reservation_id}, números: ${reservation.ticket_numbers.join(', ')}.`;
        link.href = `https://wa.me/${encodeURIComponent(state.raffle.whatsapp.replace(/\D/g, ''))}?text=${encodeURIComponent(message)}`;
        link.target = '_blank'; link.rel = 'noopener noreferrer'; link.className = 'button button-primary'; link.textContent = 'Enviar comprobante por WhatsApp'; panel.append(link);
      }
      if (state.raffle.contact_email) {
        const mail = document.createElement('a'); mail.href = `mailto:${encodeURIComponent(state.raffle.contact_email)}?subject=${encodeURIComponent('Comprobante de transferencia rifa')}&body=${encodeURIComponent(`Reserva ${reservation.reservation_id}; números: ${reservation.ticket_numbers.join(', ')}.`)}`;
        mail.className = 'button button-secondary'; mail.textContent = 'Enviar comprobante por correo'; panel.append(mail);
      }
      return;
    }
    const title = document.createElement('h3'); title.textContent = '💳 Pago inmediato — Confirmación al completar el pago';
    const explanation = document.createElement('p'); explanation.textContent = 'Paga con tarjeta si PayPal ofrece el pago como invitado en tu país. PayPal puede solicitar iniciar sesión según la región y la configuración de tu cuenta.';
    const mount = document.createElement('div'); mount.id = 'paypal-buttons';
    const info = document.createElement('p'); info.className = 'hint'; info.textContent = 'Los boletos se confirman únicamente después de verificar el pago con PayPal en el servidor.';
    panel.append(title, explanation, mount, info);
    loadPayPalButtons(mount).catch(error => { showStatus(`PayPal no está disponible: ${error.message}`, 'error'); });
  }

  async function loadPayPalButtons(mount) {
    if (state.paypalLoading) return;
    state.paypalLoading = true;
    const clientId = state.config.paypalClientId;
    if (!clientId) throw new Error('falta paypalClientId público en runtime-config.json.');
    if (!window.paypal) {
      await new Promise((resolve, reject) => {
        const script = document.createElement('script');
        script.src = `https://www.paypal.com/sdk/js?client-id=${encodeURIComponent(clientId)}&currency=${encodeURIComponent(state.raffle.currency)}&intent=capture&components=buttons`;
        script.onload = resolve; script.onerror = () => reject(new Error('no se pudo cargar el SDK de PayPal.')); document.head.append(script);
      });
    }
    window.paypal.Buttons({
      createOrder: async () => {
        const { data, error } = await state.client.functions.invoke('paypal-checkout', { body: { action: 'create', reservationId: state.reservation.reservation_id, reservationToken: state.reservation.reservation_token } });
        if (error) throw error;
        if (!data?.orderId) throw new Error(data?.error || 'No se pudo crear la orden de pago.');
        return data.orderId;
      },
      onApprove: async (data) => {
        showStatus('Verificando el pago de forma segura…');
        const { data: result, error } = await state.client.functions.invoke('paypal-checkout', { body: { action: 'capture', reservationId: state.reservation.reservation_id, reservationToken: state.reservation.reservation_token, orderId: data.orderID } });
        if (error || !result?.confirmed) throw error || new Error(result?.error || 'No se pudo verificar el pago. No cierres la página y contacta soporte.');
        showStatus('¡Pago confirmado! Tus boletos quedaron asegurados.', 'success');
        $('payment-panel').replaceChildren();
        const message = document.createElement('p'); message.textContent = `✅ Pago confirmado. Tus números asignados permanentemente: ${state.reservation.ticket_numbers.join(', ')}.`;
        $('payment-panel').append(message);
        await loadPublicRaffle();
      },
      onError: (error) => { console.error('PayPal checkout error', error); showStatus('PayPal no pudo completar el pago. La reserva vence en el plazo indicado; puedes intentar nuevamente o contactar soporte.', 'error'); }
    }).render(mount);
  }

  async function reserve(event) {
    event.preventDefault();
    if (!state.client || !state.raffle) return;
    const form = event.currentTarget;
    if (!form.reportValidity()) return;
    const mode = new FormData(form).get('selectionMode');
    const payment = new FormData(form).get('paymentMethod');
    const nums = mode === 'manual' ? [...state.selected].sort((a,b)=>a-b) : [];
    const count = mode === 'manual' ? nums.length : Number($('ticket-count').value);
    if (!Number.isInteger(count) || count < 1 || count > 100 || (mode === 'manual' && !nums.length)) { showStatus('Selecciona una cantidad válida de boletos.', 'error'); return; }
    $('reserve-button').disabled = true;
    showStatus('Reservando números de forma segura…');
    const args = {
      p_full_name: $('full-name').value.trim(), p_identity: $('identity').value.trim(), p_address: $('address').value.trim(),
      p_country: $('country').value.trim(), p_phone: $('phone').value.trim(), p_secondary_phone: $('phone-secondary').value.trim(),
      p_email: $('email').value.trim(), p_selection_mode: mode, p_count: count, p_ticket_numbers: nums, p_payment_method: payment
    };
    try {
      const reservation = await rpc('create_rifa_reservation', args);
      displayReservation(reservation);
      showStatus('Números reservados. Completa el método de pago dentro del plazo indicado.', 'success');
      state.selected.clear();
      await loadPublicRaffle();
    } catch (error) {
      console.error('Reservation failed', error);
      const message = String(error.message || '');
      showStatus(message.includes('procesado por otro') ? 'Este número está siendo procesado por otro participante. Por favor elige otro o intenta más tarde.' : `No se pudo reservar: ${message}`, 'error');
      if (mode === 'manual') await loadTicketPage();
    } finally { $('reserve-button').disabled = false; }
  }

  async function init() {
    $('registration-form').addEventListener('submit', reserve);
    document.querySelectorAll('input[name="selectionMode"]').forEach(radio => radio.addEventListener('change', async () => {
      const manual = document.querySelector('input[name="selectionMode"]:checked').value === 'manual';
      $('manual-panel').classList.toggle('hidden', !manual); $('automatic-panel').classList.toggle('hidden', manual);
      if (manual) { state.page = 1; await loadTicketPage(); }
    }));
    $('lightbox-close').addEventListener('click', () => $('lightbox').classList.add('hidden'));
    $('lightbox').addEventListener('click', event => { if (event.target === $('lightbox')) $('lightbox').classList.add('hidden'); });
    try { await loadConfig(); await loadPublicRaffle(); setInterval(() => loadPublicRaffle().catch(error => console.warn('Rifa refresh failed', error)), 30000); }
    catch (error) { console.error('Rifa initialization failed', error); showStatus(error.message || 'No se pudo cargar la rifa.', 'error'); $('registration-section').classList.add('hidden'); }
  }
  document.addEventListener('DOMContentLoaded', init);
})();
