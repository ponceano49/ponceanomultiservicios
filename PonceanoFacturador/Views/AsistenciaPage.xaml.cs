using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Extensions.Logging;
using PonceanoFacturador.Models;
using PonceanoFacturador.Services;

namespace PonceanoFacturador.Views;

public partial class AsistenciaPage : ContentPage
{
    private static readonly string[] Dias = { "Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado" };
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    private readonly ILogger<AsistenciaPage> _logger;
    private bool _busy;

    public AsistenciaPage(DatabaseService db, AuthService auth, ILogger<AsistenciaPage> logger)
    {
        InitializeComponent();
        _db = db;
        _auth = auth;
        _logger = logger;
        DiaPicker.ItemsSource = Dias;
        DiaPicker.SelectedIndex = (int)DateTime.Today.DayOfWeek;
        DesdePicker.Date = HastaPicker.Date = DateTime.Today;
        HoraEntradaPicker.Time = new TimeSpan(8, 0, 0);
        HoraSalidaPicker.Time = new TimeSpan(17, 0, 0);
        DescansoEntry.Text = "60";
        EmpleadoPicker.ItemDisplayBinding = new Binding(nameof(Empleado.NombreCompleto));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarEmpleadosAsync();
        await CargarRegistrosAsync();
    }

    private string? UsuarioId => _auth.CurrentUser?.IdFirebase;

    private async Task CargarEmpleadosAsync()
    {
        if (string.IsNullOrWhiteSpace(UsuarioId))
        {
            EmpleadoPicker.ItemsSource = null;
            MensajeLabel.Text = "Inicia sesión para consultar la asistencia.";
            return;
        }
        try
        {
            var empleados = await _db.BuscarEmpleadosAsync(UsuarioId);
            EmpleadoPicker.ItemsSource = empleados;
            if (EmpleadoPicker.SelectedIndex < 0 && empleados.Count > 0) EmpleadoPicker.SelectedIndex = 0;
            ActualizarNombreEmpleado();
            await CargarHorarioAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo cargar el personal para asistencia.");
            MensajeLabel.Text = ex is InvalidOperationException ? ex.Message : "No se pudo cargar la lista de empleados.";
        }
    }

    private async Task CargarRegistrosAsync()
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return;
        var desde = DesdePicker.Date ?? DateTime.Today;
        var hasta = HastaPicker.Date ?? DateTime.Today;
        if (desde > hasta)
        {
            MensajeLabel.Text = "La fecha inicial no puede ser posterior a la final.";
            return;
        }
        try
        {
            var registros = await _db.GetRegistrosAsistenciaAsync(UsuarioId, desde, hasta, DepartamentoEntry.Text?.Trim() ?? string.Empty);
            AsistenciaLista.ItemsSource = registros;
            MensajeLabel.Text = string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo consultar el reporte de asistencia.");
            MensajeLabel.Text = ex is InvalidOperationException ? ex.Message : "No se pudo cargar el reporte de asistencia.";
        }
    }

    private async void OnConsultarClicked(object? sender, EventArgs e) => await CargarRegistrosAsync();

    private async void OnHorarioSelectionChanged(object? sender, EventArgs e)
    {
        ActualizarNombreEmpleado();
        await CargarHorarioAsync();
    }

    private void ActualizarNombreEmpleado()
    {
        EmpleadoNombreLabel.Text = EmpleadoPicker.SelectedItem is Empleado empleado
            ? empleado.NombreCompleto
            : "Selecciona un empleado";
    }

    private async Task CargarHorarioAsync()
    {
        if (EmpleadoPicker.SelectedItem is not Empleado empleado || string.IsNullOrWhiteSpace(UsuarioId) || DiaPicker.SelectedIndex is < 0 or > 6) return;
        try
        {
            var horario = (await _db.GetHorariosEmpleadoAsync(empleado.Id, UsuarioId))
                .FirstOrDefault(item => item.DiaSemana == DiaPicker.SelectedIndex);
            if (horario is null)
            {
                HoraEntradaPicker.Time = new TimeSpan(8, 0, 0);
                HoraSalidaPicker.Time = new TimeSpan(17, 0, 0);
                DescansoEntry.Text = "60";
                return;
            }
            if (TimeOnly.TryParseExact(horario.HoraEntrada, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var entrada)) HoraEntradaPicker.Time = entrada.ToTimeSpan();
            if (TimeOnly.TryParseExact(horario.HoraSalida, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var salida)) HoraSalidaPicker.Time = salida.ToTimeSpan();
            DescansoEntry.Text = horario.MinutosDescanso.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo cargar el horario semanal del empleado.");
            MensajeLabel.Text = "No se pudo cargar el horario guardado.";
        }
    }

    private async void OnGuardarHorarioClicked(object? sender, EventArgs e)
    {
        if (_busy || !ObtenerEmpleadoSeleccionado(out var empleado, out var usuarioId)) return;
        if (DiaPicker.SelectedIndex is < 0 or > 6)
        {
            MensajeLabel.Text = "Selecciona el día del horario.";
            return;
        }
        if (!int.TryParse(DescansoEntry.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var descanso) || descanso is < 0 or > 240)
        {
            MensajeLabel.Text = "El descanso debe ser entre 0 y 240 minutos.";
            return;
        }

        try
        {
            var horario = new HorarioEmpleado
            {
                UsuarioId = usuarioId,
                EmpleadoId = empleado.Id,
                DiaSemana = DiaPicker.SelectedIndex,
                HoraEntrada = (HoraEntradaPicker.Time ?? TimeSpan.Zero).ToString("hh\\:mm", CultureInfo.InvariantCulture),
                HoraSalida = (HoraSalidaPicker.Time ?? TimeSpan.Zero).ToString("hh\\:mm", CultureInfo.InvariantCulture),
                MinutosDescanso = descanso
            };
            await _db.GuardarHorarioEmpleadoAsync(horario, usuarioId);
            MensajeLabel.Text = $"Horario de {Dias[horario.DiaSemana]} guardado.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo guardar el horario de asistencia.");
            MensajeLabel.Text = ex is InvalidOperationException or ArgumentException ? ex.Message : "No se pudo guardar el horario.";
        }
    }

    private async void OnEntradaClicked(object? sender, EventArgs e)
    {
        if (_busy || !ObtenerEmpleadoSeleccionado(out var empleado, out var usuarioId)) return;
        await EjecutarAsync(() => _db.RegistrarEntradaAsync(empleado.Id, usuarioId, DateTime.UtcNow), "Entrada registrada.");
    }

    private async void OnSalidaClicked(object? sender, EventArgs e)
    {
        if (_busy || !ObtenerEmpleadoSeleccionado(out var empleado, out var usuarioId)) return;
        await EjecutarAsync(() => _db.RegistrarSalidaAsync(empleado.Id, usuarioId, DateTime.UtcNow), "Salida registrada.");
    }

    private async void OnIncidenciaClicked(object? sender, EventArgs e)
    {
        if (_busy || !ObtenerEmpleadoSeleccionado(out var empleado, out var usuarioId)) return;
        var tipo = await DisplayActionSheetAsync("Tipo de incidencia", "Cancelar", null, "Ausencia", "Permiso", "Vacaciones");
        if (string.IsNullOrWhiteSpace(tipo) || tipo == "Cancelar") return;
        var motivo = await DisplayPromptAsync(tipo, "Motivo o detalle", "Guardar", "Cancelar", maxLength: 250);
        if (motivo is null) return;
        var fecha = DesdePicker.Date ?? DateTime.Today;
        await EjecutarAsync(() => _db.RegistrarIncidenciaAsistenciaAsync(empleado.Id, usuarioId, fecha, tipo, motivo), $"{tipo} registrada.");
    }

    private async Task EjecutarAsync(Func<Task> operacion, string mensajeExito)
    {
        _busy = true;
        try
        {
            await operacion();
            MensajeLabel.Text = mensajeExito;
            await CargarRegistrosAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo registrar una operación de asistencia.");
            MensajeLabel.Text = ex is InvalidOperationException or ArgumentException ? ex.Message : "No se pudo guardar el registro de asistencia.";
        }
        finally { _busy = false; }
    }

    private bool ObtenerEmpleadoSeleccionado([NotNullWhen(true)] out Empleado? empleado, out string usuarioId)
    {
        empleado = EmpleadoPicker.SelectedItem as Empleado;
        usuarioId = UsuarioId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(usuarioId))
        {
            MensajeLabel.Text = "Inicia sesión antes de registrar asistencia.";
            return false;
        }
        if (empleado is null)
        {
            MensajeLabel.Text = "Registra o selecciona un empleado primero.";
            return false;
        }
        return true;
    }
}
