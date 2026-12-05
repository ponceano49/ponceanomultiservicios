using PonceanoFacturador.Models;

var basic = new[] { FuncionPlanLicencia.FacturacionBasica, FuncionPlanLicencia.RegistroClientes };
var intermediate = new[] { FuncionPlanLicencia.InventarioCompleto, FuncionPlanLicencia.CuentasPorCobrar };
var advanced = new[] { FuncionPlanLicencia.Compras, FuncionPlanLicencia.Proveedores, FuncionPlanLicencia.Bancos,
    FuncionPlanLicencia.Caja, FuncionPlanLicencia.ReportesAvanzados, FuncionPlanLicencia.CambioContrasena };

foreach (var plan in Enum.GetValues<NivelPlanLicencia>())
{
    foreach (var feature in basic) Check(CatalogoPlanesLicencia.Incluye(plan, feature), $"{plan} incluye {feature}");
    foreach (var feature in intermediate) Check(CatalogoPlanesLicencia.Incluye(plan, feature) == (plan != NivelPlanLicencia.Lite), $"{plan}: {feature}");
    foreach (var feature in advanced) Check(CatalogoPlanesLicencia.Incluye(plan, feature) == (plan == NivelPlanLicencia.Avanzado), $"{plan}: {feature}");
}
Check(Enum.GetValues<DuracionPlanLicencia>().Select(value => (int)value).SequenceEqual(new[] { 1, 3, 6, 12 }), "duraciones disponibles");
CheckInvalid(() => CatalogoPlanesLicencia.Incluye((NivelPlanLicencia)99, FuncionPlanLicencia.FacturacionBasica));
CheckInvalid(() => CatalogoPlanesLicencia.Incluye(NivelPlanLicencia.Lite, (FuncionPlanLicencia)99));
Console.WriteLine("CatalogoPlanesChecks: pruebas superadas.");

static void Check(bool success, string name)
{
    if (!success) throw new InvalidOperationException(name);
}

static void CheckInvalid(Action action)
{
    try { action(); }
    catch (ArgumentOutOfRangeException) { return; }
    throw new InvalidOperationException("Se aceptó un valor desconocido.");
}
