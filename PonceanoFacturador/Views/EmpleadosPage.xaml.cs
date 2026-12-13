using Microsoft.Extensions.Logging;
using PonceanoFacturador.Models;
using PonceanoFacturador.Services;

namespace PonceanoFacturador.Views;

public partial class EmpleadosPage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<EmpleadosPage> _logger;
    private int _searchVersion;

    public EmpleadosPage(DatabaseService db, AuthService auth, ILoggerFactory loggerFactory, ILogger<EmpleadosPage> logger)
    {
        InitializeComponent();
        _db = db;
        _auth = auth;
        _loggerFactory = loggerFactory;
        _logger = logger;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _searchVersion++;
    }

    private async Task CargarAsync()
    {
        var version = ++_searchVersion;
        var usuarioId = _auth.CurrentUser?.IdFirebase;
        if (string.IsNullOrWhiteSpace(usuarioId))
        {
            EmpleadosLista.ItemsSource = null;
            MensajeLabel.Text = "Inicia sesión para consultar las fichas de empleados.";
            return;
        }

        try
        {
            var texto = BuscarBar.Text?.Trim() ?? string.Empty;
            var empleados = await _db.BuscarEmpleadosAsync(usuarioId, texto);
            if (version != _searchVersion) return;
            EmpleadosLista.ItemsSource = empleados;
            MensajeLabel.Text = string.Empty;
        }
        catch (Exception ex)
        {
            if (version != _searchVersion) return;
            _logger.LogError(ex, "No se pudo cargar la lista de empleados.");
            MensajeLabel.Text = ex is InvalidOperationException ? ex.Message : "No se pudieron cargar los empleados. Inténtalo de nuevo.";
        }
    }

    private async void OnBuscarChanged(object? sender, TextChangedEventArgs e) => await CargarAsync();

    private async void OnNuevoClicked(object? sender, EventArgs e)
    {
        await AbrirFichaAsync(null);
    }

    private async void OnEditarClicked(object? sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: Empleado empleado })
            await AbrirFichaAsync(empleado);
    }

    private async Task AbrirFichaAsync(Empleado? empleado)
    {
        try
        {
            await Navigation.PushAsync(new EmpleadoEditarPage(
                _db, _auth, _loggerFactory.CreateLogger<EmpleadoEditarPage>(), empleado));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo abrir la ficha del empleado.");
            await DisplayAlertAsync("Recursos humanos", "No se pudo abrir la ficha. Inténtalo de nuevo.", "Aceptar");
        }
    }
}
