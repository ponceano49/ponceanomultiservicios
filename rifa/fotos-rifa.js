(() => {
  'use strict';
  const base = document.currentScript.src;
  window.fotosRifa = [
    ['fotos-vehiculo/carro-1.jpg', 'Vehículo de la rifa, vista 1'],
    ['fotos-vehiculo/carro-2.jpg', 'Vehículo de la rifa, vista 2'],
    ['fotos-vehiculo/carro-1.jpg', 'Vehículo de la rifa, vista 3'],
    ['fotos-vehiculo/carro-4.jpg', 'Vehículo de la rifa, vista 4'],
    ['fotos-vehiculo/carro-5.jpg', 'Vehículo de la rifa, vista 5'],
    ['fotos-vehiculo/carro-1.jpg', 'Vehículo de la rifa, vista 6'],
    ['fotos-vehiculo/carro-2.jpg', 'Vehículo de la rifa, vista 7'],
    ['fotos-vehiculo/carro-4.jpg', 'Vehículo de la rifa, vista 8']
  ].map(([path, descripcion]) => ({ url_foto: new URL(path, base).href, descripcion }));
})();
