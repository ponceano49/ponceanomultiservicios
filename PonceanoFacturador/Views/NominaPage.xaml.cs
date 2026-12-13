using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PonceanoFacturador.Models;
using PonceanoFacturador.Services;

namespace PonceanoFacturador.Views;

public partial class NominaPage : ContentPage
{
    private static readonly CultureInfo MonedaCultura = CultureInfo.GetCultureInfo("es-DO");
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<NominaPage> _logger;
    private ConfiguracionNomina _configuracion = ConfiguracionNomina.CrearValoresIniciales();
    private ResultadoNomina? _resultado;
    private bool _busy;

    public NominaPage(DatabaseService db, AuthService auth, ILoggerFactory loggerFactory, ILogger<NominaPage> logger)
    {
        InitializeComponent();
        _db = db;
        _auth = auth;
        _loggerFactory = loggerFactory;
        _logger = logger;
        PeriodoPicker.Date = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarAsync();
    }

    private string? UsuarioId => _auth.CurrentUser?.IdFirebase;

    private async Task CargarAsync()
    {
        var usuarioId = UsuarioId;
        if (string.IsNullOrWhiteSpace(usuarioId))
        {
            EmpleadoPicker.ItemsSource = null;
            RecibosLista.ItemsSource = null;
            EstadoLabel.Text = "Inicia sesión para consultar nóminas.";
            return;
        }
        try
        {
            _configuracion = await _db.ObtenerConfiguracionNominaAsync(usuarioId);
            EmpleadoPicker.ItemsSource = (await _db.BuscarEmpleadosAsync(usuarioId)).Where(item => item.Estado == "Activo").ToList();
            if (EmpleadoPicker.SelectedIndex < 0 && EmpleadoPicker.ItemsSource is IList<Empleado> empleados && empleados.Count > 0)
                EmpleadoPicker.SelectedIndex = 0;
            RecibosLista.ItemsSource = await _db.GetRecibosNominaAsync(usuarioId);
            EstadoLabel.Text = string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo cargar el módulo de nómina.");
            EstadoLabel.Text = ex is InvalidOperationException ? ex.Message : "No se pudo cargar la nómina.";
        }
    }

    private async void OnActualizarClicked(object? sender, EventArgs e) => await CargarAsync();

    private async void OnConfiguracionClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId))
        {
            EstadoLabel.Text = "Inicia sesión para configurar la nómina.";
            return;
        }
        try
        {
            await Navigation.PushModalAsync(new NavigationPage(new ConfiguracionNominaPage(
                _db, UsuarioId, _loggerFactory.CreateLogger<ConfiguracionNominaPage>())));
            await CargarAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo abrir la configuración de nómina.");
            EstadoLabel.Text = "No se pudo abrir la configuración de nómina.";
        }
    }

    private void OnCalcularClicked(object? sender, EventArgs e)
    {
        _resultado = null;
        if (!TryCalcular(out var empleado, out var entrada, out var error))
        {
            ResultadoLabel.Text = "Selecciona un empleado y corrige los datos para ver el cálculo.";
            EstadoLabel.Text = error;
            return;
        }
        try
        {
            _resultado = CalculadoraNomina.Calcular(empleado, entrada, _configuracion);
            ResultadoLabel.Text = CrearResumen(empleado, _resultado, PeriodoPicker.Date ?? DateTime.Today);
            EstadoLabel.Text = "Vista previa; aún no se ha guardado ni pagado.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo calcular la vista previa de nómina.");
            ResultadoLabel.Text = "No hay un cálculo válido para mostrar.";
            EstadoLabel.Text = ex is InvalidOperationException or ArgumentException
                ? ex.Message
                : "No se pudo calcular la nómina.";
        }
    }

    private async void OnGuardarClicked(object? sender, EventArgs e)
    {
        if (_busy) return;
        var usuarioId = UsuarioId;
        if (string.IsNullOrWhiteSpace(usuarioId))
        {
            EstadoLabel.Text = "Inicia sesión antes de generar un recibo.";
            return;
        }
        if (!TryCalcular(out var empleado, out var entrada, out var error))
        {
            EstadoLabel.Text = error;
            return;
        }

        try
        {
            _resultado = CalculadoraNomina.Calcular(empleado, entrada, _configuracion);
            var periodo = PeriodoPicker.Date ?? DateTime.Today;
            var recibo = new ReciboNomina
            {
                UsuarioId = usuarioId,
                EmpleadoId = empleado.Id,
                Anio = periodo.Year,
                Mes = periodo.Month,
                EmpleadoNombre = empleado.NombreCompleto,
                EmpleadoCedula = empleado.Cedula,
                DetalleJson = JsonSerializer.Serialize(_resultado),
                ConfiguracionJson = JsonSerializer.Serialize(_configuracion),
                FechaGeneracionUtc = DateTime.UtcNow
            };
            _busy = true;
            GuardarButton.IsEnabled = CalcularButton.IsEnabled = false;
            await _db.GuardarReciboNominaAsync(recibo, usuarioId);
            ResultadoLabel.Text = CrearResumen(empleado, _resultado, periodo);
            RecibosLista.ItemsSource = await _db.GetRecibosNominaAsync(usuarioId);
            EstadoLabel.Text = "Recibo generado y guardado. El registro no confirma un pago bancario.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo guardar el recibo de nómina.");
            EstadoLabel.Text = ex is InvalidOperationException or ArgumentException
                ? ex.Message
                : "No se pudo guardar el recibo. Inténtalo de nuevo.";
        }
        finally
        {
            _busy = false;
            GuardarButton.IsEnabled = CalcularButton.IsEnabled = true;
        }
    }

    private bool TryCalcular(out Empleado empleado, out EntradaNomina entrada, out string error)
    {
        empleado = EmpleadoPicker.SelectedItem as Empleado ?? null!;
        entrada = new EntradaNomina();
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(UsuarioId)) { error = "Inicia sesión para calcular la nómina."; return false; }
        if (empleado is null) { error = "Registra y selecciona un empleado activo."; return false; }
        if (!LeerEntero(DiasEntry.Text, "días pagados", out var dias)) { error = "Indica entre 1 y 30 días pagados."; return false; }
        if (!LeerDecimal(HorasExtraEntry.Text, "horas extra ordinarias", out var extra) ||
            !LeerDecimal(HorasFeriadoEntry.Text, "horas extra feriado", out var feriado) ||
            !LeerDecimal(HorasNocturnasEntry.Text, "horas nocturnas", out var nocturnas) ||
            !LeerDecimal(BonificacionesEntry.Text, "bonificaciones", out var bonificaciones) ||
            !LeerDecimal(ComisionesEntry.Text, "comisiones", out var comisiones) ||
            !LeerDecimal(IncentivosEntry.Text, "incentivos", out var incentivos) ||
            !LeerDecimal(PrestamosEntry.Text, "préstamos", out var prestamos) ||
            !LeerDecimal(AdelantosEntry.Text, "adelantos", out var adelantos) ||
            !LeerDecimal(OtrasDeduccionesEntry.Text, "otras deducciones", out var otras))
        {
            error = "Completa todos los montos y horas con valores numéricos válidos.";
            return false;
        }
        entrada = new EntradaNomina
        {
            DiasPagados = dias,
            HorasExtraOrdinarias = extra,
            HorasExtraFeriado = feriado,
            HorasNocturnas = nocturnas,
            Bonificaciones = bonificaciones,
            Comisiones = comisiones,
            Incentivos = incentivos,
            DeduccionPrestamo = prestamos,
            DeduccionAdelanto = adelantos,
            OtrasDeducciones = otras
        };
        return true;
    }

    private static bool LeerEntero(string? texto, string nombre, out int valor) =>
        int.TryParse(texto?.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out valor) && valor is >= 1 and <= 30;

    private static bool LeerDecimal(string? texto, string nombre, out decimal valor)
    {
        texto = texto?.Trim() ?? string.Empty;
        if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.CurrentCulture, out valor) &&
            !decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out valor)) return false;
        return valor >= 0;
    }

    private static string CrearResumen(Empleado empleado, ResultadoNomina resultado, DateTime periodo)
    {
        var lineas = new List<string>
        {
            $"Empleado: {empleado.NombreCompleto} · Cédula: {empleado.Cedula}",
            $"Período: {periodo:MM/yyyy} · Categoría salario mínimo: {empleado.CategoriaSalarioMinimo}",
            string.Empty,
            "INGRESOS"
        };
        lineas.AddRange(resultado.Conceptos.Where(concepto => concepto.Tipo == "Ingreso").Select(concepto => $"  {concepto.Nombre}: {Moneda(concepto.Monto)}"));
        lineas.Add($"  Total bruto: {Moneda(resultado.TotalBruto)}");
        lineas.Add(string.Empty);
        lineas.Add("DEDUCCIONES DEL EMPLEADO");
        lineas.Add($"  Base SFS/AFP (tope aplicado): {Moneda(resultado.BaseCotizacion)}");
        lineas.AddRange(resultado.Conceptos.Where(concepto => concepto.Tipo == "Deducción").Select(concepto => $"  {concepto.Nombre}: {Moneda(concepto.Monto)}"));
        lineas.Add($"  Total deducciones: {Moneda(resultado.TotalDeducciones)}");
        lineas.Add($"NETO A PAGAR: {Moneda(resultado.NetoPagar)}");
        lineas.Add(string.Empty);
        lineas.Add("COSTO DEL EMPLEADOR (informativo; no se descuenta del neto)");
        lineas.Add($"  SFS empleador: {Moneda(resultado.AporteSfsEmpleador)} · AFP empleador: {Moneda(resultado.AporteAfpEmpleador)}");
        lineas.Add($"  INFOTEP: {Moneda(resultado.AporteInfotepEmpleador)} · Costo total: {Moneda(resultado.CostoTotalEmpleador)}");
        lineas.Add(string.Empty);
        lineas.Add("PROVISIONES INFORMATIVAS (no pagadas en este recibo)");
        lineas.Add($"  Vacaciones acumuladas del período: {resultado.DiasVacacionesAcumulados:N2} días");
        lineas.Add($"  Regalía proporcional estimada del período: {Moneda(resultado.RegaliaProporcionalInformativa)}");
        lineas.Add(string.Empty);
        lineas.Add($"Valor hora usado: {Moneda(resultado.ValorHoraOrdinaria)} · Base mensual para ISR: {Moneda(resultado.BaseIsr)}");
        lineas.Add("Cálculo generado con los parámetros configurados por la empresa; no certifica el pago ni sustituye la revisión de nómina.");
        return string.Join(Environment.NewLine, lineas);
    }

    private static string Moneda(decimal monto) => $"RD$ {monto.ToString("N2", MonedaCultura)}";

    private async void OnReciboPdfClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: ReciboNomina recibo }) return;
        try
        {
            var ruta = await new ReciboNominaPdfService(_db).CrearAsync(recibo);
            await Share.Default.RequestAsync(new ShareFileRequest($"Recibo nómina {recibo.EmpleadoNombre} {recibo.PeriodoVisual}", new ShareFile(ruta)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo generar o compartir el recibo de nómina {ReciboId}.", recibo.Id);
            await DisplayAlertAsync("Recibo de nómina", ex is InvalidOperationException ? ex.Message : "No se pudo generar el PDF del recibo.", "Aceptar");
        }
    }
}
