using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using PonceanoFacturador.Models;
using PonceanoFacturador.Services;

namespace PonceanoFacturador.Views;

public sealed class ImportacionDatosPage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    private readonly ImportacionDatosService _importador;
    private readonly ILogger<ImportacionDatosPage> _logger;
    private readonly Picker _tipoPicker = new() { Title = "Qué datos importar" };
    private readonly Label _estado = new() { TextColor = Color.FromArgb("#C0392B"), FontSize = 13 };
    private readonly Label _resumen = new() { TextColor = Color.FromArgb("#425A70"), FontSize = 14 };
    private readonly VerticalStackLayout _filasPreview = new() { Spacing = 3 };
    private readonly VerticalStackLayout _historial = new() { Spacing = 4 };
    private readonly Button _confirmar = new() { Text = "Confirmar importación", BackgroundColor = Color.FromArgb("#55B85B"), TextColor = Colors.White, IsEnabled = false };
    private VistaPreviaImportacion<Cliente>? _previewClientes;
    private VistaPreviaImportacion<Articulo>? _previewProductos;
    private bool _busy;

    public ImportacionDatosPage(DatabaseService db, AuthService auth, ImportacionDatosService importador, ILogger<ImportacionDatosPage> logger)
    {
        _db = db;
        _auth = auth;
        _importador = importador;
        _logger = logger;
        Title = "Importación de datos";
        _tipoPicker.ItemsSource = new[] { "Clientes", "Productos / Inventario" };
        _tipoPicker.SelectedIndex = 0;
        _tipoPicker.SelectedIndexChanged += (_, _) => LimpiarVistaPrevia();
        _confirmar.Clicked += OnConfirmarClicked;

        var plantillaClientes = new Button { Text = "Descargar plantilla de clientes" };
        plantillaClientes.Clicked += async (_, _) => await CompartirPlantillaAsync(TipoImportacionDatos.Clientes);
        var plantillaProductos = new Button { Text = "Descargar plantilla de productos" };
        plantillaProductos.Clicked += async (_, _) => await CompartirPlantillaAsync(TipoImportacionDatos.Productos);
        var seleccionar = new Button { Text = "Seleccionar archivo CSV o Excel (.xlsx)", BackgroundColor = Color.FromArgb("#378BC5"), TextColor = Colors.White };
        seleccionar.Clicked += OnSeleccionarArchivoClicked;

        var contenido = new VerticalStackLayout { Padding = 18, Spacing = 10, MaximumWidthRequest = 900, HorizontalOptions = LayoutOptions.Center };
        contenido.Children.Add(new Label { Text = "Importación de datos", FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#425A70") });
        contenido.Children.Add(new Label { Text = "El archivo se valida primero. Solo los registros válidos y no duplicados se importan al confirmar.", FontSize = 13, TextColor = Color.FromArgb("#60788F") });
        contenido.Children.Add(_tipoPicker);
        contenido.Children.Add(new VerticalStackLayout { Spacing = 6, Children = { plantillaClientes, plantillaProductos } });
        contenido.Children.Add(seleccionar);
        contenido.Children.Add(_resumen);
        contenido.Children.Add(_filasPreview);
        contenido.Children.Add(_confirmar);
        contenido.Children.Add(_estado);
        contenido.Children.Add(new Label { Text = "Historial de importaciones", FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#536A7D"), Margin = new Thickness(0, 12, 0, 0) });
        contenido.Children.Add(_historial);
        Content = new ScrollView { Content = contenido };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarHistorialAsync();
    }

    private TipoImportacionDatos TipoSeleccionado => _tipoPicker.SelectedIndex == 1 ? TipoImportacionDatos.Productos : TipoImportacionDatos.Clientes;

    private async void OnSeleccionarArchivoClicked(object? sender, EventArgs e)
    {
        if (_busy) return;
        try
        {
            var formatos = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                [DevicePlatform.WinUI] = new[] { ".csv", ".xlsx" },
                [DevicePlatform.Android] = new[] { "text/csv", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
                [DevicePlatform.iOS] = new[] { "public.comma-separated-values-text", "org.openxmlformats.spreadsheetml.sheet" },
                [DevicePlatform.MacCatalyst] = new[] { "public.comma-separated-values-text", "org.openxmlformats.spreadsheetml.sheet" }
            });
            var archivo = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Selecciona archivo CSV o Excel", FileTypes = formatos });
            if (archivo is null) return;
            await using var stream = await archivo.OpenReadAsync();
            _busy = true;
            _estado.Text = "Analizando archivo…";
            _confirmar.IsEnabled = false;
            if (TipoSeleccionado == TipoImportacionDatos.Clientes)
            {
                _previewClientes = await _importador.AnalizarClientesAsync(stream, archivo.FileName, await _db.GetAllClientesAsync());
                _previewProductos = null;
                MostrarPreview(_previewClientes, fila => fila.Registro is null
                    ? fila.Error
                    : $"{fila.Registro.Nombre} · {fila.Registro.RncCedula} · {fila.Registro.Telefono} · {fila.Registro.Correo}");
            }
            else
            {
                _previewProductos = await _importador.AnalizarProductosAsync(stream, archivo.FileName, await _db.GetArticulosAsync());
                _previewClientes = null;
                MostrarPreview(_previewProductos, fila => fila.Registro is null
                    ? fila.Error
                    : $"{fila.Registro.Codigo} — {fila.Registro.Descripcion} · RD$ {fila.Registro.Precio:N2} · Stock: {fila.Registro.Stock}");
            }
            _confirmar.IsEnabled = (_previewClientes?.Validos ?? _previewProductos?.Validos ?? 0) > 0;
            _estado.Text = "Revisa la vista previa y confirma solo cuando los datos estén correctos.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo analizar el archivo de importación.");
            _estado.Text = ex is InvalidOperationException ? ex.Message : "No se pudo leer el archivo. Revisa el formato e inténtalo de nuevo.";
            _resumen.Text = string.Empty;
            _filasPreview.Children.Clear();
            _confirmar.IsEnabled = false;
        }
        finally { _busy = false; }
    }

    private void MostrarPreview<T>(VistaPreviaImportacion<T> preview, Func<FilaImportacion<T>, string> texto)
    {
        _filasPreview.Children.Clear();
        _resumen.Text = $"Archivo: {preview.NombreArchivo} · Válidos: {preview.Validos} · Errores: {preview.ConError} · Duplicados: {preview.Duplicados}";
        foreach (var fila in preview.Filas.Take(100))
        {
            var detalle = texto(fila);
            var color = fila.Valida ? "#2F6B45" : "#C0392B";
            _filasPreview.Children.Add(new Label
            {
                Text = $"Fila {fila.NumeroFila}: {detalle}{(fila.Duplicado ? " [DUPLICADO]" : fila.Valida ? " [OK]" : " [ERROR]")}",
                TextColor = Color.FromArgb(color),
                FontSize = 12
            });
        }
        if (preview.Filas.Count > 100)
            _filasPreview.Children.Add(new Label { Text = $"Vista limitada a 100 de {preview.Filas.Count} filas.", FontSize = 12, TextColor = Color.FromArgb("#718096") });
    }

    private async void OnConfirmarClicked(object? sender, EventArgs e)
    {
        if (_busy) return;
        var usuarioId = _auth.CurrentUser?.IdFirebase;
        if (string.IsNullOrWhiteSpace(usuarioId))
        {
            _estado.Text = "Inicia sesión antes de importar datos.";
            return;
        }
        var total = _previewClientes?.Validos ?? _previewProductos?.Validos ?? 0;
        if (total == 0) return;
        if (!await DisplayAlertAsync("Confirmar importación", $"Se importarán {total} registro(s) válidos. Los errores y duplicados se omitirán. ¿Continuar?", "Importar", "Cancelar")) return;

        try
        {
            _busy = true;
            _confirmar.IsEnabled = false;
            int importados;
            if (_previewClientes is not null)
            {
                var clientes = _previewClientes.Filas.Where(fila => fila.Valida).Select(fila => fila.Registro!).ToList();
                importados = await _db.ImportarClientesAsync(usuarioId, _previewClientes.NombreArchivo, clientes, _previewClientes.ConError, _previewClientes.Duplicados);
            }
            else if (_previewProductos is not null)
            {
                var productos = _previewProductos.Filas.Where(fila => fila.Valida).Select(fila => fila.Registro!).ToList();
                importados = await _db.ImportarArticulosAsync(usuarioId, _previewProductos.NombreArchivo, productos, _previewProductos.ConError, _previewProductos.Duplicados);
            }
            else return;

            _estado.Text = $"Importación completada: {importados} registro(s) agregados. Revisa el historial abajo.";
            LimpiarVistaPrevia();
            await CargarHistorialAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo confirmar la importación de datos.");
            _estado.Text = ex is InvalidOperationException ? ex.Message : "La importación falló y no se guardaron registros.";
        }
        finally { _busy = false; _confirmar.IsEnabled = false; }
    }

    private void LimpiarVistaPrevia()
    {
        _previewClientes = null;
        _previewProductos = null;
        _resumen.Text = string.Empty;
        _filasPreview.Children.Clear();
        _confirmar.IsEnabled = false;
    }

    private async Task CargarHistorialAsync()
    {
        var usuarioId = _auth.CurrentUser?.IdFirebase;
        if (string.IsNullOrWhiteSpace(usuarioId)) return;
        try
        {
            _historial.Children.Clear();
            var historial = await _db.ObtenerHistorialImportacionesAsync(usuarioId);
            if (historial.Count == 0)
            {
                _historial.Children.Add(new Label { Text = "No hay importaciones registradas.", TextColor = Color.FromArgb("#718096") });
                return;
            }
            foreach (var item in historial.Take(50))
                _historial.Children.Add(new Label
                {
                    Text = $"{item.FechaUtc.ToLocalTime():dd/MM/yyyy HH:mm} · {item.TipoDatos} · {item.NombreArchivo} · Válidos: {item.RegistrosValidos} · Importados: {item.RegistrosImportados} · Errores: {item.RegistrosConError} · Duplicados: {item.RegistrosDuplicados}",
                    FontSize = 12,
                    TextColor = Color.FromArgb("#425A70")
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo cargar el historial de importaciones.");
            _estado.Text = "No se pudo cargar el historial de importaciones.";
        }
    }

    private async Task CompartirPlantillaAsync(TipoImportacionDatos tipo)
    {
        try
        {
            using var libro = new XLWorkbook();
            var hoja = libro.Worksheets.Add(tipo == TipoImportacionDatos.Clientes ? "Clientes" : "Productos");
            var encabezados = tipo == TipoImportacionDatos.Clientes
                ? new[] { "Nombre", "RNC/Cédula", "Teléfono", "Correo", "Dirección" }
                : ["Código", "Descripción", "Precio", "ITBIS", "Inventario", "StockMínimo", "ÚltimoCosto", "TipoBienServicio"];
            for (var index = 0; index < encabezados.Length; index++)
            {
                hoja.Cell(1, index + 1).Value = encabezados[index];
                hoja.Cell(1, index + 1).Style.Font.Bold = true;
            }
            hoja.Columns().AdjustToContents();
            var ruta = Path.Combine(FileSystem.CacheDirectory, $"plantilla-{(tipo == TipoImportacionDatos.Clientes ? "clientes" : "productos")}.xlsx");
            await using (var stream = File.Create(ruta)) libro.SaveAs(stream);
            await Share.Default.RequestAsync(new ShareFileRequest("Plantilla de importación", new ShareFile(ruta)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo generar la plantilla de importación {Tipo}.", tipo);
            _estado.Text = "No se pudo generar la plantilla. Inténtalo de nuevo.";
        }
    }
}
