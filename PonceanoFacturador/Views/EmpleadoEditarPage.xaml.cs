using System.Globalization;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using PonceanoFacturador.Models;
using PonceanoFacturador.Services;

namespace PonceanoFacturador.Views;

public partial class EmpleadoEditarPage : ContentPage
{
    private const long MaximoDocumentoBytes = 15 * 1024 * 1024;
    private static readonly HashSet<string> ExtensionesPermitidas = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".doc", ".docx"
    };
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    private readonly ILogger<EmpleadoEditarPage> _logger;
    private Empleado? _empleado;
    private bool _busy;
    private bool _documentosCargados;

    public EmpleadoEditarPage(DatabaseService db, AuthService auth, ILogger<EmpleadoEditarPage> logger, Empleado? empleado = null)
    {
        InitializeComponent();
        _db = db;
        _auth = auth;
        _logger = logger;
        _empleado = empleado;
        CategoriaSalarioPicker.ItemsSource = new[] { Empleado.CategoriaGeneral, Empleado.CategoriaZonaFranca, Empleado.CategoriaServicioDomestico, Empleado.CategoriaMenorEdad };
        TipoContratoPicker.ItemsSource = new[] { "Indefinido", "Temporal", "Por obra o servicio", "Consultoría" };
        EstadoPicker.ItemsSource = new[] { "Activo", "Suspendido", "Renunciado", "Despedido" };
        TituloLabel.Text = empleado is null ? "Nuevo empleado" : "Editar ficha del empleado";
        CargarFicha(empleado);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_documentosCargados) return;
        _documentosCargados = true;
        await CargarDocumentosAsync();
    }

    private void CargarFicha(Empleado? empleado)
    {
        if (empleado is null)
        {
            FechaIngresoPicker.Date = DateTime.Today;
            CategoriaSalarioPicker.SelectedItem = Empleado.CategoriaGeneral;
            TipoContratoPicker.SelectedItem = "Indefinido";
            EstadoPicker.SelectedItem = "Activo";
            return;
        }

        NombreEntry.Text = empleado.NombreCompleto;
        CedulaEntry.Text = empleado.Cedula;
        DireccionEntry.Text = empleado.Direccion;
        TelefonoEntry.Text = empleado.Telefono;
        CorreoEntry.Text = empleado.Correo;
        FechaIngresoPicker.Date = empleado.FechaIngreso.Date;
        CargoEntry.Text = empleado.Cargo;
        DepartamentoEntry.Text = empleado.Departamento;
        SueldoBaseEntry.Text = empleado.SueldoBase.ToString("0.00", CultureInfo.CurrentCulture);
        CategoriaSalarioPicker.SelectedItem = empleado.CategoriaSalarioMinimo;
        TipoContratoPicker.SelectedItem = empleado.TipoContrato;
        EstadoPicker.SelectedItem = empleado.Estado;
        ArsEntry.Text = empleado.Ars;
        AfpEntry.Text = empleado.Afp;
        NumeroSfsEntry.Text = empleado.NumeroSeguridadSocial;
        SujetoIsrCheck.IsChecked = empleado.SujetoRetencionIsr;
    }

    private async Task CargarDocumentosAsync()
    {
        if (_empleado is null)
        {
            DocumentosLista.ItemsSource = null;
            return;
        }

        var usuarioId = _auth.CurrentUser?.IdFirebase;
        if (string.IsNullOrWhiteSpace(usuarioId))
        {
            MensajeLabel.Text = "Inicia sesión para consultar los documentos del empleado.";
            return;
        }

        try
        {
            DocumentosLista.ItemsSource = await _db.GetDocumentosEmpleadoAsync(_empleado.Id, usuarioId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudieron cargar los documentos del empleado {EmpleadoId}.", _empleado.Id);
            MensajeLabel.Text = ex is InvalidOperationException ? ex.Message : "No se pudieron cargar los documentos adjuntos.";
        }
    }

    private async void OnGuardarClicked(object? sender, EventArgs e)
    {
        if (_busy) return;
        var usuarioId = _auth.CurrentUser?.IdFirebase;
        if (string.IsNullOrWhiteSpace(usuarioId))
        {
            MensajeLabel.Text = "Inicia sesión antes de guardar la ficha.";
            return;
        }

        var nombre = NombreEntry.Text?.Trim() ?? string.Empty;
        var cedulaIngresada = CedulaEntry.Text?.Trim() ?? string.Empty;
        var cedula = string.Concat(cedulaIngresada.Where(char.IsDigit));
        var direccion = DireccionEntry.Text?.Trim() ?? string.Empty;
        var telefono = TelefonoEntry.Text?.Trim() ?? string.Empty;
        var correo = CorreoEntry.Text?.Trim() ?? string.Empty;
        var cargo = CargoEntry.Text?.Trim() ?? string.Empty;
        var departamento = DepartamentoEntry.Text?.Trim() ?? string.Empty;
        var sueldoTexto = SueldoBaseEntry.Text?.Trim() ?? string.Empty;

        if (nombre.Length is 0 or > 150)
            MensajeLabel.Text = "El nombre completo es obligatorio y no puede superar 150 caracteres.";
        else if (cedulaIngresada.Any(caracter => !char.IsDigit(caracter) && caracter is not '-' and not ' ') || cedula.Length != 11)
            MensajeLabel.Text = "La cédula debe contener 11 dígitos; puedes escribirla con guiones.";
        else if (direccion.Length > 250 || telefono.Length > 30 || correo.Length > 254)
            MensajeLabel.Text = "Revisa la longitud de la dirección, teléfono o correo.";
        else if (correo.Length > 0 && (!MailAddress.TryCreate(correo, out var direccionCorreo) || direccionCorreo.Address != correo))
            MensajeLabel.Text = "Introduce un correo electrónico válido o deja el campo vacío.";
        else if (cargo.Length is 0 or > 120 || departamento.Length > 120)
            MensajeLabel.Text = "El cargo es obligatorio y los campos laborales no pueden superar 120 caracteres.";
        else if (!decimal.TryParse(sueldoTexto, NumberStyles.Number, CultureInfo.CurrentCulture, out var sueldo) &&
                 !decimal.TryParse(sueldoTexto, NumberStyles.Number, CultureInfo.InvariantCulture, out sueldo))
            MensajeLabel.Text = "Introduce un sueldo base válido.";
        else if (sueldo < 0)
            MensajeLabel.Text = "El sueldo base no puede ser negativo.";
        else if (CategoriaSalarioPicker.SelectedItem is not string categoriaSalario || TipoContratoPicker.SelectedItem is not string tipoContrato || EstadoPicker.SelectedItem is not string estado)
            MensajeLabel.Text = "Selecciona la categoría salarial, el tipo de contrato y el estado del empleado.";
        else
        {
            _busy = true;
            ActualizarBotones(false);
            try
            {
                var empleado = new Empleado
                {
                    Id = _empleado?.Id ?? Guid.Empty,
                    UsuarioId = usuarioId,
                    NombreCompleto = nombre,
                    Cedula = cedula,
                    Direccion = direccion,
                    Telefono = telefono,
                    Correo = correo,
                    FechaIngreso = FechaIngresoPicker.Date ?? DateTime.Today,
                    Cargo = cargo,
                    Departamento = departamento,
                    SueldoBase = sueldo,
                    CategoriaSalarioMinimo = categoriaSalario,
                    TipoContrato = tipoContrato,
                    Estado = estado,
                    Ars = ArsEntry.Text?.Trim() ?? string.Empty,
                    Afp = AfpEntry.Text?.Trim() ?? string.Empty,
                    NumeroSeguridadSocial = NumeroSfsEntry.Text?.Trim() ?? string.Empty,
                    SujetoRetencionIsr = SujetoIsrCheck.IsChecked
                };
                await _db.GuardarEmpleadoAsync(empleado, usuarioId);
                _empleado = empleado;
                TituloLabel.Text = "Editar ficha del empleado";
                GuardarButton.Text = "Guardar cambios";
                MensajeLabel.Text = "Ficha guardada. Puedes adjuntar los documentos del empleado.";
                await CargarDocumentosAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo guardar la ficha del empleado.");
                MensajeLabel.Text = ex is InvalidOperationException or ArgumentException
                    ? ex.Message
                    : "No se pudo guardar la ficha. Verifica los datos e inténtalo de nuevo.";
            }
            finally
            {
                _busy = false;
                ActualizarBotones(true);
            }
        }
    }

    private async void OnAdjuntarClicked(object? sender, EventArgs e)
    {
        if (_busy) return;
        if (_empleado is null)
        {
            MensajeLabel.Text = "Guarda primero la ficha para poder adjuntar documentos.";
            return;
        }

        var usuarioId = _auth.CurrentUser?.IdFirebase;
        if (string.IsNullOrWhiteSpace(usuarioId))
        {
            MensajeLabel.Text = "Inicia sesión antes de adjuntar documentos.";
            return;
        }

        try
        {
            var archivo = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Selecciona un documento del empleado" });
            if (archivo is null) return;
            var extension = Path.GetExtension(archivo.FileName);
            if (!ExtensionesPermitidas.Contains(extension))
                throw new InvalidOperationException("El formato no está permitido. Usa PDF, JPG, PNG, DOC o DOCX.");

            _busy = true;
            ActualizarBotones(false);
            var documentoId = Guid.NewGuid();
            var carpeta = Path.Combine(FileSystem.AppDataDirectory, "RecursosHumanos", "Empleados", _empleado.Id.ToString("N"));
            Directory.CreateDirectory(carpeta);
            var rutaCompleta = Path.Combine(carpeta, documentoId.ToString("N") + extension.ToLowerInvariant());
            long tamano = 0;
            try
            {
                await using var origen = await archivo.OpenReadAsync();
                await using var destino = new FileStream(rutaCompleta, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                var buffer = new byte[81920];
                int leidos;
                while ((leidos = await origen.ReadAsync(buffer)) > 0)
                {
                    tamano += leidos;
                    if (tamano > MaximoDocumentoBytes)
                        throw new InvalidOperationException("El documento supera el límite de 15 MB.");
                    await destino.WriteAsync(buffer.AsMemory(0, leidos));
                }
            }
            catch
            {
                if (File.Exists(rutaCompleta)) File.Delete(rutaCompleta);
                throw;
            }

            var documento = new DocumentoEmpleado
            {
                Id = documentoId,
                UsuarioId = usuarioId,
                EmpleadoId = _empleado.Id,
                NombreArchivo = Path.GetFileName(archivo.FileName),
                RutaArchivo = Path.GetRelativePath(FileSystem.AppDataDirectory, rutaCompleta),
                TipoContenido = ObtenerTipoContenido(extension),
                TamanoBytes = tamano,
                FechaCreacionUtc = DateTime.UtcNow
            };
            try
            {
                await _db.GuardarDocumentoEmpleadoAsync(documento, usuarioId);
            }
            catch
            {
                if (File.Exists(rutaCompleta)) File.Delete(rutaCompleta);
                throw;
            }
            MensajeLabel.Text = "Documento adjuntado correctamente.";
            await CargarDocumentosAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo adjuntar un documento al empleado.");
            MensajeLabel.Text = ex is InvalidOperationException or ArgumentException
                ? ex.Message
                : "No se pudo adjuntar el documento. Inténtalo de nuevo.";
        }
        finally
        {
            _busy = false;
            ActualizarBotones(true);
        }
    }

    private async void OnAbrirDocumentoClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: DocumentoEmpleado documento }) return;
        try
        {
            var ruta = ResolverRutaDocumento(documento.RutaArchivo);
            if (!File.Exists(ruta)) throw new FileNotFoundException("El archivo adjunto ya no está disponible.");
            await Launcher.Default.OpenAsync(new OpenFileRequest(documento.NombreArchivo, new ReadOnlyFile(ruta)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo abrir el documento {DocumentoId} del empleado.", documento.Id);
            await DisplayAlertAsync("Documento", ex is FileNotFoundException ? ex.Message : "No se pudo abrir el documento adjunto.", "Aceptar");
        }
    }

    private async void OnQuitarDocumentoClicked(object? sender, EventArgs e)
    {
        if (_busy || sender is not Button { CommandParameter: DocumentoEmpleado documento }) return;
        var usuarioId = _auth.CurrentUser?.IdFirebase;
        if (string.IsNullOrWhiteSpace(usuarioId)) return;
        if (!await DisplayAlertAsync("Quitar documento", $"¿Deseas quitar {documento.NombreArchivo} de esta ficha?", "Quitar", "Cancelar")) return;

        _busy = true;
        ActualizarBotones(false);
        try
        {
            var ruta = ResolverRutaDocumento(documento.RutaArchivo);
            if (await _db.EliminarDocumentoEmpleadoAsync(documento.Id, usuarioId) == 0)
                throw new InvalidOperationException("El documento ya no existe. Actualiza la ficha.");
            try
            {
                if (File.Exists(ruta)) File.Delete(ruta);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(ex, "Se quitó el registro del adjunto {DocumentoId}, pero no se pudo borrar el archivo local.", documento.Id);
                MensajeLabel.Text = "El documento se quitó de la ficha, pero no se pudo borrar el archivo local.";
                await CargarDocumentosAsync();
                return;
            }
            MensajeLabel.Text = "Documento quitado de la ficha.";
            await CargarDocumentosAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo quitar el documento {DocumentoId} del empleado.", documento.Id);
            MensajeLabel.Text = ex is InvalidOperationException ? ex.Message : "No se pudo quitar el documento. Inténtalo de nuevo.";
        }
        finally
        {
            _busy = false;
            ActualizarBotones(true);
        }
    }

    private static string ResolverRutaDocumento(string rutaRelativa)
    {
        if (string.IsNullOrWhiteSpace(rutaRelativa) || Path.IsPathRooted(rutaRelativa))
            throw new InvalidOperationException("La ruta del documento adjunto no es válida.");
        var raiz = Path.GetFullPath(FileSystem.AppDataDirectory);
        var ruta = Path.GetFullPath(Path.Combine(raiz, rutaRelativa));
        var prefijoRaiz = raiz.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var comparacionRutas = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!ruta.StartsWith(prefijoRaiz, comparacionRutas))
            throw new InvalidOperationException("La ruta del documento adjunto no es válida.");
        return ruta;
    }

    private static string ObtenerTipoContenido(string extension) => extension.ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".doc" => "application/msword",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        _ => "application/octet-stream"
    };

    private void ActualizarBotones(bool habilitados)
    {
        GuardarButton.IsEnabled = habilitados;
        CancelarButton.IsEnabled = habilitados;
        AdjuntarButton.IsEnabled = habilitados;
    }

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        if (!_busy) await Navigation.PopAsync();
    }
}
