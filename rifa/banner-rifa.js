(() => {
  const configUrl = new URL('runtime-config.json', document.currentScript.src);
  async function loadBannerPhoto() {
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
  loadBannerPhoto().catch(error => console.error('Banner de rifa:', error));
})();
