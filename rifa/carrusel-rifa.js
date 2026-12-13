(() => {
  'use strict';

  window.mostrarCarruselRifa = (root, photos) => {
    root.replaceChildren();
    const valid = [];
    for (const photo of photos || []) {
      try {
        const url = new URL(photo.url_foto);
        if (url.protocol === 'https:' || url.protocol === 'http:') valid.push({ url: url.href, description: photo.descripcion || 'Vehículo de la rifa' });
        else console.warn('Se omitió una URL de foto con protocolo no permitido.');
      } catch (error) {
        console.warn('Se omitió una URL de foto inválida.', error);
      }
    }
    if (!valid.length) {
      root.textContent = photos?.length ? 'No hay fotos disponibles.' : 'Las fotos del vehículo se publicarán aquí.';
      return;
    }

    const stage = document.createElement('div'); stage.className = 'carousel-stage';
    const figure = document.createElement('figure');
    const image = document.createElement('img');
    const caption = document.createElement('figcaption');
    image.addEventListener('error', () => {
      caption.textContent = 'No se pudo cargar esta foto del vehículo.';
      console.error('No se pudo cargar la foto del vehículo:', image.src);
    });
    figure.append(image, caption);
    let index = 0;
    const render = () => {
      const photo = valid[index];
      image.src = photo.url;
      image.alt = photo.description;
      caption.textContent = `${photo.description} · ${index + 1} de ${valid.length}`;
    };
    if (valid.length === 1) {
      stage.append(figure); root.append(stage); render(); return;
    }

    let timer;
    let running = true;
    const move = offset => { index = (index + offset + valid.length) % valid.length; render(); };
    const start = () => { clearInterval(timer); if (running) timer = setInterval(() => move(1), 5000); };
    const previous = document.createElement('button'); previous.type = 'button'; previous.className = 'button-secondary'; previous.textContent = '‹'; previous.setAttribute('aria-label', 'Foto anterior');
    const next = document.createElement('button'); next.type = 'button'; next.className = 'button-secondary'; next.textContent = '›'; next.setAttribute('aria-label', 'Foto siguiente');
    previous.addEventListener('click', () => { move(-1); start(); });
    next.addEventListener('click', () => { move(1); start(); });
    const pause = document.createElement('button'); pause.type = 'button'; pause.className = 'button-secondary carousel-pause'; pause.textContent = 'Pausar carrusel';
    pause.addEventListener('click', () => {
      running = !running;
      pause.textContent = running ? 'Pausar carrusel' : 'Reanudar carrusel';
      start();
    });
    stage.append(previous, figure, next);
    root.append(stage, pause);
    render();
    start();
  };
})();
