using System.Text.Json;
using SQLite;

namespace PonceanoFacturador.Models;

public sealed class ConceptoNomina
{
    public string Nombre { get; set; } = string.Empty;
    public decimal Monto { get; set; }
    public string Tipo { get; set; } = string.Empty;
}

public sealed class ResultadoNomina
{
    public decimal SueldoBaseMensual { get; set; }
    public int DiasPagados { get; set; }
    public decimal SueldoProporcional { get; set; }
    public decimal ValorHoraOrdinaria { get; set; }
    public decimal HorasExtraOrdinarias { get; set; }
    public decimal PagoHorasExtraOrdinarias { get; set; }
    public decimal HorasExtraFeriado { get; set; }
    public decimal PagoHorasExtraFeriado { get; set; }
    public decimal HorasNocturnas { get; set; }
    public decimal RecargoNocturno { get; set; }
    public decimal Bonificaciones { get; set; }
    public decimal Comisiones { get; set; }
    public decimal Incentivos { get; set; }
    public decimal TotalBruto { get; set; }
    public decimal BaseCotizacion { get; set; }
    public decimal AporteSfsEmpleado { get; set; }
    public decimal AporteAfpEmpleado { get; set; }
    public decimal BaseIsr { get; set; }
    public decimal RetencionIsr { get; set; }
    public decimal DeduccionPrestamo { get; set; }
    public decimal DeduccionAdelanto { get; set; }
    public decimal OtrasDeducciones { get; set; }
    public decimal TotalDeducciones { get; set; }
    public decimal NetoPagar { get; set; }
    public decimal AporteSfsEmpleador { get; set; }
    public decimal AporteAfpEmpleador { get; set; }
    public decimal AporteInfotepEmpleador { get; set; }
    public decimal CostoTotalEmpleador { get; set; }
    public decimal DiasVacacionesAcumulados { get; set; }
    public decimal RegaliaProporcionalInformativa { get; set; }
    public List<ConceptoNomina> Conceptos { get; set; } = [];
}

[Table("ReciboNomina")]
public sealed class ReciboNomina
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed("IX_ReciboNomina_Usuario_Empleado_Periodo", 1, Unique = true)]
    public string UsuarioId { get; set; } = string.Empty;
    [Indexed("IX_ReciboNomina_Usuario_Empleado_Periodo", 2, Unique = true)]
    public Guid EmpleadoId { get; set; }
    [Indexed("IX_ReciboNomina_Usuario_Empleado_Periodo", 3, Unique = true)]
    public int Anio { get; set; }
    [Indexed("IX_ReciboNomina_Usuario_Empleado_Periodo", 4, Unique = true)]
    public int Mes { get; set; }
    public string EmpleadoNombre { get; set; } = string.Empty;
    public string EmpleadoCedula { get; set; } = string.Empty;
    public string DetalleJson { get; set; } = "{}";
    public string ConfiguracionJson { get; set; } = "{}";
    public DateTime FechaGeneracionUtc { get; set; }

    [Ignore]
    public ResultadoNomina Resultado => JsonSerializer.Deserialize<ResultadoNomina>(DetalleJson) ?? new();
    [Ignore]
    public string PeriodoVisual => $"{Mes:D2}/{Anio}";
}

public sealed class EntradaNomina
{
    public int DiasPagados { get; set; } = 30;
    public decimal HorasExtraOrdinarias { get; set; }
    public decimal HorasExtraFeriado { get; set; }
    public decimal HorasNocturnas { get; set; }
    public decimal Bonificaciones { get; set; }
    public decimal Comisiones { get; set; }
    public decimal Incentivos { get; set; }
    public decimal DeduccionPrestamo { get; set; }
    public decimal DeduccionAdelanto { get; set; }
    public decimal OtrasDeducciones { get; set; }
}
