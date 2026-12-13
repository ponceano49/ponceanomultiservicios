using PonceanoFacturador.Models;

namespace PonceanoFacturador.Services;

public sealed class PlantillaInventarioService
{
    public sealed record GiroPlantilla(string Codigo, string Nombre, IReadOnlyList<PlantillaProducto> Productos);

    private static readonly GiroPlantilla[] Giros =
    [
        Crear("FARMACIA", "Farmacia", "FAR", [
            ("Medicamento", "Medicamentos", 350m, 220m), ("Vitamina", "Vitaminas y suplementos", 450m, 300m),
            ("Cuidado", "Cuidado personal", 275m, 180m), ("PrimerosAuxilios", "Primeros auxilios", 175m, 110m)
        ]),
        Crear("LICORERIA", "Licorería", "LIC", [
            ("Ron", "Ron", 900m, 650m), ("Whisky", "Whisky", 1450m, 1100m),
            ("Cerveza", "Cerveza", 180m, 125m), ("Vino", "Vino", 750m, 520m), ("Refresco", "Refresco", 75m, 45m)
        ]),
        Crear("FERRETERIA", "Ferretería", "FER", [
            ("Martillo", "Martillo", 650m, 420m), ("Taladro", "Taladro", 3500m, 2600m),
            ("Tornillo", "Caja de tornillos", 250m, 150m), ("Cemento", "Saco de cemento", 500m, 390m), ("Pintura", "Pintura galón", 1450m, 1050m)
        ]),
        Crear("COLMADO", "Colmado", "COL", [
            ("Arroz", "Arroz 5 lb", 275m, 220m), ("Aceite", "Aceite vegetal", 350m, 280m),
            ("Huevos", "Cartón de huevos", 375m, 300m), ("Leche", "Leche", 95m, 70m), ("Pan", "Pan", 80m, 45m)
        ]),
        Crear("RESTAURANTE", "Restaurante", "RES", [
            ("Comida", "Plato del día", 350m, 180m), ("Bebida", "Bebida", 125m, 55m),
            ("Desayuno", "Desayuno", 300m, 150m), ("Postre", "Postre", 180m, 90m), ("Delivery", "Servicio de entrega", 150m, 50m)
        ]),
        Crear("ALMACEN", "Almacén", "ALM", [
            ("Camiseta", "Camiseta", 600m, 380m), ("Pantalon", "Pantalón", 950m, 600m),
            ("Zapato", "Zapato", 1800m, 1200m), ("Accesorio", "Accesorio", 350m, 220m)
        ]),
        Crear("SERVICIO", "Servicios profesionales", "SER", [
            ("Consulta", "Consulta profesional", 1500m, 0m), ("ServicioTecnico", "Servicio técnico", 2000m, 500m),
            ("Entrega", "Servicio de entrega", 500m, 150m), ("Repuesto", "Repuesto o insumo", 350m, 220m)
        ])
    ];

    public IReadOnlyList<GiroPlantilla> ObtenerGiros() => Giros;

    public GiroPlantilla? Obtener(string codigo) => Giros.FirstOrDefault(giro => string.Equals(giro.Codigo, codigo, StringComparison.OrdinalIgnoreCase));

    private static GiroPlantilla Crear(string codigo, string nombre, string prefijo, (string Codigo, string Nombre, decimal Venta, decimal Costo)[] productos) =>
        new(codigo, nombre, productos.Select((producto, indice) => new PlantillaProducto
        {
            UsuarioId = string.Empty,
            GiroCodigo = codigo,
            Codigo = $"{prefijo}-{indice + 1:000}",
            Nombre = producto.Nombre,
            Categoria = producto.Codigo,
            PrecioVenta = producto.Venta,
            PrecioCosto = producto.Costo,
            Confirmada = false
        }).ToList());
}
