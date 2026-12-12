using PonceanoFacturador.Models;

namespace PonceanoFacturador.Services;

public static class CalculadoraNomina
{
    public static ResultadoNomina Calcular(Empleado empleado, EntradaNomina entrada, ConfiguracionNomina configuracion)
    {
        ArgumentNullException.ThrowIfNull(empleado);
        ArgumentNullException.ThrowIfNull(entrada);
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        if (entrada.DiasPagados is < 0 or > 30) throw new ArgumentOutOfRangeException(nameof(entrada.DiasPagados), "Los días pagados deben estar entre 0 y 30.");
        ValidarNoNegativo(nameof(entrada.HorasExtraOrdinarias), entrada.HorasExtraOrdinarias);
        ValidarNoNegativo(nameof(entrada.HorasExtraFeriado), entrada.HorasExtraFeriado);
        ValidarNoNegativo(nameof(entrada.HorasNocturnas), entrada.HorasNocturnas);
        ValidarNoNegativo(nameof(entrada.Bonificaciones), entrada.Bonificaciones);
        ValidarNoNegativo(nameof(entrada.Comisiones), entrada.Comisiones);
        ValidarNoNegativo(nameof(entrada.Incentivos), entrada.Incentivos);
        ValidarNoNegativo(nameof(entrada.DeduccionPrestamo), entrada.DeduccionPrestamo);
        ValidarNoNegativo(nameof(entrada.DeduccionAdelanto), entrada.DeduccionAdelanto);
        ValidarNoNegativo(nameof(entrada.OtrasDeducciones), entrada.OtrasDeducciones);

        var salarioMinimo = ObtenerSalarioMinimo(empleado.CategoriaSalarioMinimo, configuracion);
        var salarioProporcional = Redondear(empleado.SueldoBase / 30m * entrada.DiasPagados);
        var minimoProporcional = Redondear(salarioMinimo / 30m * entrada.DiasPagados);
        if (salarioProporcional < minimoProporcional)
            throw new InvalidOperationException($"El sueldo proporcional ({salarioProporcional:N2}) es menor al salario mínimo configurado para la categoría {empleado.CategoriaSalarioMinimo} ({minimoProporcional:N2}). Revisa la categoría y los días pagados.");

        var valorHora = empleado.SueldoBase / configuracion.DiasLaboralesMensuales / configuracion.HorasLaboralesDiarias;
        var pagoExtraOrdinario = Redondear(valorHora * entrada.HorasExtraOrdinarias * (1m + configuracion.HoraExtraOrdinariaRecargoPorcentaje / 100m));
        var pagoExtraFeriado = Redondear(valorHora * entrada.HorasExtraFeriado * (1m + configuracion.HoraExtraFeriadoRecargoPorcentaje / 100m));
        var recargoNocturno = Redondear(valorHora * entrada.HorasNocturnas * configuracion.RecargoNocturnoPorcentaje / 100m);
        var bruto = Redondear(salarioProporcional + pagoExtraOrdinario + pagoExtraFeriado + recargoNocturno + entrada.Bonificaciones + entrada.Comisiones + entrada.Incentivos);
        var baseCotizacion = Math.Min(bruto, configuracion.TopeCotizacionMensual);
        var sfsEmpleado = Redondear(baseCotizacion * configuracion.SfsEmpleadoPorcentaje / 100m);
        var afpEmpleado = Redondear(baseCotizacion * configuracion.AfpEmpleadoPorcentaje / 100m);
        var baseIsr = Math.Max(0m, bruto - sfsEmpleado - afpEmpleado);
        var isr = empleado.SujetoRetencionIsr ? CalcularIsr(baseIsr, configuracion) : 0m;
        var deducciones = Redondear(sfsEmpleado + afpEmpleado + isr + entrada.DeduccionPrestamo + entrada.DeduccionAdelanto + entrada.OtrasDeducciones);
        if (deducciones > bruto) throw new InvalidOperationException("Las deducciones superan el sueldo bruto; ajusta los descuentos antes de generar la nómina.");

        var sfsEmpleador = Redondear(baseCotizacion * configuracion.SfsEmpleadorPorcentaje / 100m);
        var afpEmpleador = Redondear(baseCotizacion * configuracion.AfpEmpleadorPorcentaje / 100m);
        var infotep = Redondear(bruto * configuracion.InfotepEmpleadorPorcentaje / 100m);
        var diasVacaciones = Redondear(configuracion.VacacionesDiasPorMes * entrada.DiasPagados / 30m, 4);
        var regalia = Redondear(bruto / configuracion.RegaliaMesesPorSueldo);

        var resultado = new ResultadoNomina
        {
            SueldoBaseMensual = empleado.SueldoBase,
            DiasPagados = entrada.DiasPagados,
            SueldoProporcional = salarioProporcional,
            ValorHoraOrdinaria = Redondear(valorHora, 4),
            HorasExtraOrdinarias = entrada.HorasExtraOrdinarias,
            PagoHorasExtraOrdinarias = pagoExtraOrdinario,
            HorasExtraFeriado = entrada.HorasExtraFeriado,
            PagoHorasExtraFeriado = pagoExtraFeriado,
            HorasNocturnas = entrada.HorasNocturnas,
            RecargoNocturno = recargoNocturno,
            Bonificaciones = entrada.Bonificaciones,
            Comisiones = entrada.Comisiones,
            Incentivos = entrada.Incentivos,
            TotalBruto = bruto,
            BaseCotizacion = baseCotizacion,
            AporteSfsEmpleado = sfsEmpleado,
            AporteAfpEmpleado = afpEmpleado,
            BaseIsr = baseIsr,
            RetencionIsr = isr,
            DeduccionPrestamo = entrada.DeduccionPrestamo,
            DeduccionAdelanto = entrada.DeduccionAdelanto,
            OtrasDeducciones = entrada.OtrasDeducciones,
            TotalDeducciones = deducciones,
            NetoPagar = Redondear(bruto - deducciones),
            AporteSfsEmpleador = sfsEmpleador,
            AporteAfpEmpleador = afpEmpleador,
            AporteInfotepEmpleador = infotep,
            CostoTotalEmpleador = Redondear(bruto + sfsEmpleador + afpEmpleador + infotep),
            DiasVacacionesAcumulados = diasVacaciones,
            RegaliaProporcionalInformativa = regalia
        };
        resultado.Conceptos = CrearConceptos(resultado);
        return resultado;
    }

    public static decimal CalcularIsr(decimal baseImponibleMensual, ConfiguracionNomina configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        if (baseImponibleMensual <= configuracion.IsrLimite1) return 0m;
        decimal impuesto;
        if (baseImponibleMensual <= configuracion.IsrLimite2)
            impuesto = (baseImponibleMensual - configuracion.IsrLimite1) * configuracion.IsrTasa1Porcentaje / 100m;
        else if (baseImponibleMensual <= configuracion.IsrLimite3)
            impuesto = configuracion.IsrBaseTramo2 + (baseImponibleMensual - configuracion.IsrLimite2) * configuracion.IsrTasa2Porcentaje / 100m;
        else
            impuesto = configuracion.IsrBaseTramo3 + (baseImponibleMensual - configuracion.IsrLimite3) * configuracion.IsrTasa3Porcentaje / 100m;
        return Redondear(Math.Max(0m, impuesto));
    }

    public static decimal ObtenerSalarioMinimo(string categoria, ConfiguracionNomina configuracion) => categoria switch
    {
        Empleado.CategoriaGeneral => configuracion.SalarioMinimoGeneral,
        Empleado.CategoriaZonaFranca => configuracion.SalarioMinimoZonaFranca,
        Empleado.CategoriaServicioDomestico => configuracion.SalarioMinimoDomestico,
        Empleado.CategoriaMenorEdad => configuracion.SalarioMinimoMenorEdad,
        _ => throw new ArgumentException("La categoría salarial no está reconocida.", nameof(categoria))
    };

    public static decimal Redondear(decimal importe, int decimales = 2) => Math.Round(importe, decimales, MidpointRounding.AwayFromZero);

    private static void ValidarNoNegativo(string nombre, decimal valor)
    {
        if (valor < 0) throw new ArgumentOutOfRangeException(nombre, "El valor no puede ser negativo.");
    }

    private static List<ConceptoNomina> CrearConceptos(ResultadoNomina resultado)
    {
        var conceptos = new List<ConceptoNomina>
        {
            new() { Nombre = $"Sueldo proporcional ({resultado.DiasPagados} días)", Monto = resultado.SueldoProporcional, Tipo = "Ingreso" }
        };
        Agregar(conceptos, "Horas extra ordinarias", resultado.PagoHorasExtraOrdinarias, "Ingreso");
        Agregar(conceptos, "Horas extra en feriados", resultado.PagoHorasExtraFeriado, "Ingreso");
        Agregar(conceptos, "Recargo nocturno", resultado.RecargoNocturno, "Ingreso");
        Agregar(conceptos, "Bonificaciones", resultado.Bonificaciones, "Ingreso");
        Agregar(conceptos, "Comisiones", resultado.Comisiones, "Ingreso");
        Agregar(conceptos, "Incentivos", resultado.Incentivos, "Ingreso");
        Agregar(conceptos, "SFS empleado", resultado.AporteSfsEmpleado, "Deducción");
        Agregar(conceptos, "AFP empleado", resultado.AporteAfpEmpleado, "Deducción");
        Agregar(conceptos, "ISR retenido", resultado.RetencionIsr, "Deducción");
        Agregar(conceptos, "Préstamos", resultado.DeduccionPrestamo, "Deducción");
        Agregar(conceptos, "Adelantos", resultado.DeduccionAdelanto, "Deducción");
        Agregar(conceptos, "Otras deducciones", resultado.OtrasDeducciones, "Deducción");
        return conceptos;
    }

    private static void Agregar(List<ConceptoNomina> conceptos, string nombre, decimal monto, string tipo)
    {
        if (monto != 0) conceptos.Add(new ConceptoNomina { Nombre = nombre, Monto = monto, Tipo = tipo });
    }
}
