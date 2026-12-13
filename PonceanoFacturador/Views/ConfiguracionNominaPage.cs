using System.Globalization;
using Microsoft.Extensions.Logging;
using PonceanoFacturador.Models;
using PonceanoFacturador.Services;

namespace PonceanoFacturador.Views;

public sealed class ConfiguracionNominaPage : ContentPage
{
    private sealed record Parametro(string Etiqueta, Func<ConfiguracionNomina, decimal> Leer, Action<ConfiguracionNomina, decimal> Escribir, string Seccion);
    private static readonly Parametro[] Parametros =
    [
        new("Salario mínimo general mensual", c => c.SalarioMinimoGeneral, (c, v) => c.SalarioMinimoGeneral = v, "Salarios mínimos (RD$)"),
        new("Zona franca mensual", c => c.SalarioMinimoZonaFranca, (c, v) => c.SalarioMinimoZonaFranca = v, "Salarios mínimos (RD$)"),
        new("Servicio doméstico mensual", c => c.SalarioMinimoDomestico, (c, v) => c.SalarioMinimoDomestico = v, "Salarios mínimos (RD$)"),
        new("Menor de edad mensual", c => c.SalarioMinimoMenorEdad, (c, v) => c.SalarioMinimoMenorEdad = v, "Salarios mínimos (RD$)"),
        new("SFS empleado (%)", c => c.SfsEmpleadoPorcentaje, (c, v) => c.SfsEmpleadoPorcentaje = v, "Seguridad social y contribuciones"),
        new("SFS empleador (%)", c => c.SfsEmpleadorPorcentaje, (c, v) => c.SfsEmpleadorPorcentaje = v, "Seguridad social y contribuciones"),
        new("AFP empleado (%)", c => c.AfpEmpleadoPorcentaje, (c, v) => c.AfpEmpleadoPorcentaje = v, "Seguridad social y contribuciones"),
        new("AFP empleador (%)", c => c.AfpEmpleadorPorcentaje, (c, v) => c.AfpEmpleadorPorcentaje = v, "Seguridad social y contribuciones"),
        new("INFOTEP empleador (%)", c => c.InfotepEmpleadorPorcentaje, (c, v) => c.InfotepEmpleadorPorcentaje = v, "Seguridad social y contribuciones"),
        new("Tope mensual de cotización (RD$)", c => c.TopeCotizacionMensual, (c, v) => c.TopeCotizacionMensual = v, "Seguridad social y contribuciones"),
        new("Límite mensual ISR tramo 1 (RD$)", c => c.IsrLimite1, (c, v) => c.IsrLimite1 = v, "ISR mensual (RD$ y %)"),
        new("Límite mensual ISR tramo 2 (RD$)", c => c.IsrLimite2, (c, v) => c.IsrLimite2 = v, "ISR mensual (RD$ y %)"),
        new("Límite mensual ISR tramo 3 (RD$)", c => c.IsrLimite3, (c, v) => c.IsrLimite3 = v, "ISR mensual (RD$ y %)"),
        new("Tasa ISR tramo 1 (%)", c => c.IsrTasa1Porcentaje, (c, v) => c.IsrTasa1Porcentaje = v, "ISR mensual (RD$ y %)"),
        new("Tasa ISR tramo 2 (%)", c => c.IsrTasa2Porcentaje, (c, v) => c.IsrTasa2Porcentaje = v, "ISR mensual (RD$ y %)"),
        new("Tasa ISR tramo 3 (%)", c => c.IsrTasa3Porcentaje, (c, v) => c.IsrTasa3Porcentaje = v, "ISR mensual (RD$ y %)"),
        new("Impuesto base tramo 2 (RD$)", c => c.IsrBaseTramo2, (c, v) => c.IsrBaseTramo2 = v, "ISR mensual (RD$ y %)"),
        new("Impuesto base tramo 3 (RD$)", c => c.IsrBaseTramo3, (c, v) => c.IsrBaseTramo3 = v, "ISR mensual (RD$ y %)"),
        new("Recargo horas extra ordinarias (%)", c => c.HoraExtraOrdinariaRecargoPorcentaje, (c, v) => c.HoraExtraOrdinariaRecargoPorcentaje = v, "Horas y provisiones"),
        new("Recargo horas extra feriado (%)", c => c.HoraExtraFeriadoRecargoPorcentaje, (c, v) => c.HoraExtraFeriadoRecargoPorcentaje = v, "Horas y provisiones"),
        new("Recargo nocturno (%)", c => c.RecargoNocturnoPorcentaje, (c, v) => c.RecargoNocturnoPorcentaje = v, "Horas y provisiones"),
        new("Días laborales usados por mes", c => c.DiasLaboralesMensuales, (c, v) => c.DiasLaboralesMensuales = v, "Horas y provisiones"),
        new("Horas laborales usadas por día", c => c.HorasLaboralesDiarias, (c, v) => c.HorasLaboralesDiarias = v, "Horas y provisiones"),
        new("Días de vacaciones por mes trabajado", c => c.VacacionesDiasPorMes, (c, v) => c.VacacionesDiasPorMes = v, "Horas y provisiones"),
        new("Meses por sueldo de regalía", c => c.RegaliaMesesPorSueldo, (c, v) => c.RegaliaMesesPorSueldo = v, "Horas y provisiones"),
        new("Días cesantía primer año", c => c.CesantiaDiasPrimerAnio, (c, v) => c.CesantiaDiasPrimerAnio = v, "Prestaciones (parámetros para futuras fases)"),
        new("Días cesantía por año adicional", c => c.CesantiaDiasPorAnioAdicional, (c, v) => c.CesantiaDiasPorAnioAdicional = v, "Prestaciones (parámetros para futuras fases)"),
        new("Días preaviso antes del primer año", c => c.PreavisoDiasMenosDeUnAnio, (c, v) => c.PreavisoDiasMenosDeUnAnio = v, "Prestaciones (parámetros para futuras fases)"),
        new("Días preaviso desde un año", c => c.PreavisoDiasUnAnioOMas, (c, v) => c.PreavisoDiasUnAnioOMas = v, "Prestaciones (parámetros para futuras fases)")
    ];

    private readonly DatabaseService _db;
    private readonly string _usuarioId;
    private readonly ILogger<ConfiguracionNominaPage> _logger;
    private readonly Dictionary<Parametro, Entry> _entradas = [];
    private readonly Label _mensaje = new() { TextColor = Color.FromArgb("#C0392B"), FontSize = 13 };
    private readonly Button _guardar = new() { Text = "Guardar parámetros", BackgroundColor = Color.FromArgb("#55B85B"), TextColor = Colors.White, FontAttributes = FontAttributes.Bold };
    private readonly Button _volver = new() { Text = "Cancelar" };
    private bool _busy;

    public ConfiguracionNominaPage(DatabaseService db, string usuarioId, ILogger<ConfiguracionNominaPage> logger)
    {
        _db = db;
        _usuarioId = usuarioId;
        _logger = logger;
        Title = "Parámetros de nómina";
        BackgroundColor = Colors.White;
        _guardar.Clicked += OnGuardarClicked;
        _volver.Clicked += async (_, _) => await Navigation.PopModalAsync();
        var contenido = new VerticalStackLayout { Padding = 18, Spacing = 10, MaximumWidthRequest = 760, HorizontalOptions = LayoutOptions.Center };
        contenido.Children.Add(new Label { Text = "Configuración de nómina", FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#425A70") });
        contenido.Children.Add(new Label { Text = "Los porcentajes se expresan como 3.04 para 3.04%. Estos valores editables se aplican solo a esta cuenta y deben confirmarse con su asesoría antes de uso oficial.", FontSize = 12, TextColor = Color.FromArgb("#718096") });
        string? seccionActual = null;
        foreach (var parametro in Parametros)
        {
            if (!string.Equals(seccionActual, parametro.Seccion, StringComparison.Ordinal))
            {
                seccionActual = parametro.Seccion;
                contenido.Children.Add(new Label { Text = seccionActual, FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#536A7D"), Margin = new Thickness(0, 10, 0, 0) });
            }
            var entrada = new Entry { Keyboard = Keyboard.Numeric, Placeholder = parametro.Etiqueta, HorizontalOptions = LayoutOptions.Fill, Text = parametro.Leer(ConfiguracionNomina.CrearValoresIniciales()).ToString("0.####", CultureInfo.InvariantCulture) };
            _entradas.Add(parametro, entrada);
            contenido.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection { new(GridLength.Star), new(GridLength.Star) },
                Children =
                {
                    new Label { Text = parametro.Etiqueta, VerticalOptions = LayoutOptions.Center, TextColor = Color.FromArgb("#425A70"), FontSize = 13 },
                    entrada
                }
            });
            Grid.SetColumn(entrada, 1);
        }
        contenido.Children.Add(new Label { Text = "Los parámetros de cesantía y preaviso quedan almacenados para una fase posterior; no se usan para calcular este recibo mensual.", FontSize = 12, TextColor = Color.FromArgb("#718096") });
        contenido.Children.Add(_mensaje);
        contenido.Children.Add(new HorizontalStackLayout { Spacing = 8, HorizontalOptions = LayoutOptions.End, Children = { _volver, _guardar } });
        Content = new ScrollView { Content = contenido };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            var configuracion = await _db.ObtenerConfiguracionNominaAsync(_usuarioId);
            foreach (var parametro in Parametros)
                _entradas[parametro].Text = parametro.Leer(configuracion).ToString("0.####", CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo cargar la configuración de nómina.");
            _mensaje.Text = "No se pudo cargar la configuración de nómina.";
        }
    }

    private async void OnGuardarClicked(object? sender, EventArgs e)
    {
        if (_busy) return;
        var configuracion = ConfiguracionNomina.CrearValoresIniciales();
        foreach (var parametro in Parametros)
        {
            var texto = _entradas[parametro].Text?.Trim() ?? string.Empty;
            if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) &&
                !decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out valor))
            {
                _mensaje.Text = $"Introduce un valor numérico válido para {parametro.Etiqueta}.";
                return;
            }
            parametro.Escribir(configuracion, valor);
        }

        try
        {
            configuracion.Validar();
            _busy = true;
            _guardar.IsEnabled = _volver.IsEnabled = false;
            await _db.GuardarConfiguracionNominaAsync(_usuarioId, configuracion);
            await DisplayAlertAsync("Nómina", "Parámetros guardados para esta cuenta.", "Aceptar");
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo guardar la configuración de nómina.");
            _mensaje.Text = ex is ArgumentException or ArgumentOutOfRangeException ? ex.Message : "No se pudieron guardar los parámetros.";
        }
        finally
        {
            _busy = false;
            _guardar.IsEnabled = _volver.IsEnabled = true;
        }
    }
}
