namespace PonceanoFacturador.Models;

public enum NivelPlanLicencia { Lite, Intermedio, Avanzado }

public enum FuncionPlanLicencia
{
    FacturacionBasica, RegistroClientes, InventarioCompleto, CuentasPorCobrar,
    Compras, Proveedores, Bancos, Caja, ReportesAvanzados, CambioContrasena
}

public enum DuracionPlanLicencia { UnMes = 1, TresMeses = 3, SeisMeses = 6, UnAnio = 12 }

public static class CatalogoPlanesLicencia
{
    public static bool Incluye(NivelPlanLicencia plan, FuncionPlanLicencia funcion)
    {
        if (!Enum.IsDefined(plan)) throw new ArgumentOutOfRangeException(nameof(plan));
        return funcion switch
        {
            FuncionPlanLicencia.FacturacionBasica or FuncionPlanLicencia.RegistroClientes => true,
            FuncionPlanLicencia.InventarioCompleto or FuncionPlanLicencia.CuentasPorCobrar => plan is NivelPlanLicencia.Intermedio or NivelPlanLicencia.Avanzado,
            FuncionPlanLicencia.Compras or FuncionPlanLicencia.Proveedores or FuncionPlanLicencia.Bancos or FuncionPlanLicencia.Caja or
                FuncionPlanLicencia.ReportesAvanzados or FuncionPlanLicencia.CambioContrasena => plan == NivelPlanLicencia.Avanzado,
            _ => throw new ArgumentOutOfRangeException(nameof(funcion))
        };
    }
}
