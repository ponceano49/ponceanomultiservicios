(() => {
  const configUrl = new URL('runtime-config.json', document.currentScript.src);
  const photosScriptUrl = new URL('fotos-rifa.js', document.currentScript.src);
  const carouselScriptUrl = new URL('carrusel-rifa.js', document.currentScript.src);
  const loadScript = url => new Promise((resolve, reject) => {
    const script = document.createElement('script');
    script.src = url.href;
    script.onload = resolve;
    script.onerror = () => reject(new Error(`No se pudo cargar ${url.pathname}.`));
    document.head.append(script);
  });
  async function loadBannerPhoto() {
    if (!Array.isArray(window.fotosRifa)) await loadScript(photosScriptUrl);
    if (Array.isArray(window.fotosRifa) && window.fotosRifa.length) {
      if (typeof window.mostrarCarruselRifa !== 'function') await loadScript(carouselScriptUrl);
      if (typeof window.mostrarCarruselRifa !== 'function') throw new Error('No se pudo iniciar el carrusel del banner.');
      const image = document.getElementById('ponceano-rifa-photo');
      window.mostrarCarruselRifa(image.parentElement, window.fotosRifa);
      return;
    }
    console.warn('No se cargó la lista de fotos publicada; se consultará Supabase para el banner.');
    const response = await fetch(configUrl, { cache: 'no-store' });
    if (!response.ok) throw new Error('No se pudo cargar la configuración de la rifa.');
    const config = await response.json();
    if (!/^https:\/\/[a-z0-9-]+\.supabase\.co$/i.test(config.supabaseUrl || '') || !String(config.supabaseAnonKey || '').startsWith('sb_publishable_')) throw new Error('Configuración pública de Supabase inválida.');
    const url = new URL('/rest/v1/fotos_vehiculo', config.supabaseUrl);
    url.search = new URLSearchParams({ select: 'descripcion,url_foto', order: 'created_at.asc', limit: '1' }).toString();
    const photosResponse = await fetch(url, { headers: { apikey: config.supabaseAnonKey, Authorization: `Bearer ${config.supabaseAnonKey}` } });
    if (!photosResponse.ok) throw new Error('No se pudo consultar la galería de la rifa.');
    const photos = await photosResponse.json();
    if (!photos.length || !photos[0].url_foto) return;
    const image = document.getElementById('ponceano-rifa-photo');
    const message = document.getElementById('ponceano-rifa-photo-message');
    const imageUrl = new URL(photos[0].url_foto);
    if (!['https:', 'http:'].includes(imageUrl.protocol)) throw new Error('La URL de la foto no es válida.');
    image.alt = photos[0].descripcion || 'Vehículo de la rifa';
    image.addEventListener('load', () => { image.hidden = false; message.hidden = true; }, { once: true });
    image.addEventListener('error', () => { console.error('No se pudo cargar la foto del vehículo.'); }, { once: true });
    image.src = imageUrl.href;
  }
  loadBannerPhoto().catch(error => {
    console.error('Banner de rifa:', error);
    const message = document.getElementById('ponceano-rifa-photo-message');
    if (message) message.textContent = 'La galería de fotos no está disponible en este momento.';
  });
})();
