using System.Globalization;
using SQLite;

namespace PonceanoFacturador.Models;

[Table("GiroComercial")]
public sealed class GiroComercial
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed("IX_GiroComercial_Usuario", 1, Unique = true)]
    public string UsuarioId { get; set; } = string.Empty;
    [Indexed("IX_GiroComercial_Usuario", 2, Unique = true)]
    public string CodigoGiro { get; set; } = string.Empty;
    public string NombreGiro { get; set; } = string.Empty;
    public DateTime FechaConfiguracionUtc { get; set; }
}

[Table("PlantillaProducto")]
public sealed class PlantillaProducto
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed("IX_PlantillaProducto_Usuario_Giro_Codigo", 1, Unique = true)]
    public string UsuarioId { get; set; } = string.Empty;
    [Indexed("IX_PlantillaProducto_Usuario_Giro_Codigo", 2, Unique = true)]
    public string GiroCodigo { get; set; } = string.Empty;
    [Indexed("IX_PlantillaProducto_Usuario_Giro_Codigo", 3, Unique = true)]
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;

    [Ignore]
    public decimal PrecioVenta { get; set; }

    [Column("PrecioVenta")]
    public string PrecioVentaAlmacenado
    {
        get => PrecioVenta.ToString("F2", CultureInfo.InvariantCulture);
        set => PrecioVenta = decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var monto) ? monto : 0m;
    }

    [Ignore]
    public decimal PrecioCosto { get; set; }

    [Column("PrecioCosto")]
    public string PrecioCostoAlmacenado
    {
        get => PrecioCosto.ToString("F2", CultureInfo.InvariantCulture);
        set => PrecioCosto = decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var monto) ? monto : 0m;
    }

    public bool Confirmada { get; set; }
}
