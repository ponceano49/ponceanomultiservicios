using System.Globalization;
using System.Text.Json;
using SQLite;

namespace PonceanoFacturador.Models;

public sealed class ConfiguracionNomina
{
    public decimal SalarioMinimoGeneral { get; set; } = 14456m;
    public decimal SalarioMinimoZonaFranca { get; set; } = 13950m;
    public decimal SalarioMinimoDomestico { get; set; } = 9692m;
    public decimal SalarioMinimoMenorEdad { get; set; } = 9692m;
    public decimal SfsEmpleadoPorcentaje { get; set; } = 3.04m;
    public decimal SfsEmpleadorPorcentaje { get; set; } = 7.09m;
    public decimal AfpEmpleadoPorcentaje { get; set; } = 2.87m;
    public decimal AfpEmpleadorPorcentaje { get; set; } = 7.10m;
    public decimal InfotepEmpleadorPorcentaje { get; set; } = 1.00m;
    public decimal TopeCotizacionMensual { get; set; } = 266550m;
    public decimal IsrLimite1 { get; set; } = 34674m;
    public decimal IsrLimite2 { get; set; } = 52011m;
    public decimal IsrLimite3 { get; set; } = 72233m;
    public decimal IsrTasa1Porcentaje { get; set; } = 15m;
    public decimal IsrTasa2Porcentaje { get; set; } = 20m;
    public decimal IsrTasa3Porcentaje { get; set; } = 25m;
    public decimal IsrBaseTramo2 { get; set; } = 2600.55m;
    public decimal IsrBaseTramo3 { get; set; } = 6644.95m;
    public decimal HoraExtraOrdinariaRecargoPorcentaje { get; set; } = 35m;
    public decimal HoraExtraFeriadoRecargoPorcentaje { get; set; } = 100m;
    public decimal RecargoNocturnoPorcentaje { get; set; } = 15m;
    public decimal DiasLaboralesMensuales { get; set; } = 23.83m;
    public decimal HorasLaboralesDiarias { get; set; } = 8m;
    public decimal VacacionesDiasPorMes { get; set; } = 1.25m;
    public decimal RegaliaMesesPorSueldo { get; set; } = 12m;
    public decimal CesantiaDiasPrimerAnio { get; set; } = 45m;
    public decimal CesantiaDiasPorAnioAdicional { get; set; } = 45m;
    public decimal PreavisoDiasMenosDeUnAnio { get; set; } = 14m;
    public decimal PreavisoDiasUnAnioOMas { get; set; } = 28m;

    public static ConfiguracionNomina CrearValoresIniciales() => new();

    public void Validar()
    {
        var valoresNoNegativos = new (string Nombre, decimal Valor)[]
        {
            (nameof(SalarioMinimoGeneral), SalarioMinimoGeneral), (nameof(SalarioMinimoZonaFranca), SalarioMinimoZonaFranca),
            (nameof(SalarioMinimoDomestico), SalarioMinimoDomestico), (nameof(SalarioMinimoMenorEdad), SalarioMinimoMenorEdad),
            (nameof(TopeCotizacionMensual), TopeCotizacionMensual), (nameof(IsrLimite1), IsrLimite1),
            (nameof(IsrLimite2), IsrLimite2), (nameof(IsrLimite3), IsrLimite3), (nameof(IsrBaseTramo2), IsrBaseTramo2),
            (nameof(IsrBaseTramo3), IsrBaseTramo3), (nameof(HoraExtraOrdinariaRecargoPorcentaje), HoraExtraOrdinariaRecargoPorcentaje),
            (nameof(HoraExtraFeriadoRecargoPorcentaje), HoraExtraFeriadoRecargoPorcentaje), (nameof(RecargoNocturnoPorcentaje), RecargoNocturnoPorcentaje),
            (nameof(VacacionesDiasPorMes), VacacionesDiasPorMes), (nameof(CesantiaDiasPrimerAnio), CesantiaDiasPrimerAnio),
            (nameof(CesantiaDiasPorAnioAdicional), CesantiaDiasPorAnioAdicional), (nameof(PreavisoDiasMenosDeUnAnio), PreavisoDiasMenosDeUnAnio),
            (nameof(PreavisoDiasUnAnioOMas), PreavisoDiasUnAnioOMas)
        };
        foreach (var (nombre, valor) in valoresNoNegativos)
            if (valor < 0) throw new ArgumentOutOfRangeException(nombre, "El parámetro no puede ser negativo.");

        ValidarTasa(nameof(SfsEmpleadoPorcentaje), SfsEmpleadoPorcentaje);
        ValidarTasa(nameof(SfsEmpleadorPorcentaje), SfsEmpleadorPorcentaje);
        ValidarTasa(nameof(AfpEmpleadoPorcentaje), AfpEmpleadoPorcentaje);
        ValidarTasa(nameof(AfpEmpleadorPorcentaje), AfpEmpleadorPorcentaje);
        ValidarTasa(nameof(InfotepEmpleadorPorcentaje), InfotepEmpleadorPorcentaje);
        ValidarTasa(nameof(IsrTasa1Porcentaje), IsrTasa1Porcentaje);
        ValidarTasa(nameof(IsrTasa2Porcentaje), IsrTasa2Porcentaje);
        ValidarTasa(nameof(IsrTasa3Porcentaje), IsrTasa3Porcentaje);

        if (TopeCotizacionMensual <= 0 || DiasLaboralesMensuales <= 0 || HorasLaboralesDiarias <= 0 || RegaliaMesesPorSueldo <= 0)
            throw new ArgumentOutOfRangeException(nameof(TopeCotizacionMensual), "El tope, los días laborales, las horas diarias y el divisor de regalía deben ser mayores que cero.");
        if (!(IsrLimite1 < IsrLimite2 && IsrLimite2 < IsrLimite3))
            throw new ArgumentException("Los límites de los tramos del ISR deben estar en orden ascendente.");
    }

    private static void ValidarTasa(string nombre, decimal porcentaje)
    {
        if (porcentaje is < 0 or > 100) throw new ArgumentOutOfRangeException(nombre, "La tasa debe expresarse como porcentaje entre 0 y 100.");
    }
}

[Table("ConfiguracionNomina")]
public sealed class ConfiguracionNominaAlmacenada
{
    [PrimaryKey]
    public string UsuarioId { get; set; } = string.Empty;
    public string ConfiguracionJson { get; set; } = "{}";
}
