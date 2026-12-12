using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using PonceanoFacturador.Models;
using PonceanoFacturador.Services;

namespace PonceanoFacturador.Views;

public partial class ArticulosPage : ContentPage, IShellToolbarActionPage
{
    public Button ShellToolbarActionButton => NuevoButton;

    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    private readonly ILogger<ArticulosPage> _logger;
    private readonly PlantillaInventarioService _plantillas;
    private readonly ILoggerFactory _loggerFactory;
    private List<Articulo> _articulos = new();
    private bool? _mobileHeader;

    public ArticulosPage(DatabaseService db, AuthService auth, ILogger<ArticulosPage> logger, PlantillaInventarioService plantillas, ILoggerFactory loggerFactory)
    {
        InitializeComponent();
        _db = db; _auth = auth; _logger = logger; _plantillas = plantillas; _loggerFactory = loggerFactory;
#if ANDROID
        TituloHeader.IsVisible = NuevoButton.IsVisible = false;
#endif
        ToolbarItems.Remove(ToolbarItems.First(item => item.Text == "+ Nuevo"));
    }

    private void OnHeaderSizeChanged(object? sender, EventArgs e)
    {
        var mobile = HeaderGrid.Width < 600;
        if (_mobileHeader == mobile) return;
        _mobileHeader = mobile;
        HeaderGrid.ColumnDefinitions.Clear();
        HeaderGrid.RowDefinitions.Clear();
        if (mobile)
        {
            HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            HeaderGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            HeaderGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(ImportarExportarMenu, 0);
            Grid.SetColumn(ImportarExportarMenu, 0);
            Grid.SetRow(BuscarBar, 1);
            Grid.SetColumn(BuscarBar, 0);
            Grid.SetColumnSpan(BuscarBar, 3);
            BuscarBar.HeightRequest = 48;
        }
        else
        {
            foreach (var width in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Star, new GridLength(360) })
                HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition(width));
            HeaderGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(TituloHeader, 0);
            Grid.SetColumn(TituloHeader, 0);
            Grid.SetRow(NuevoButton, 0);
            Grid.SetColumn(NuevoButton, 1);
            Grid.SetRow(ImportarExportarMenu, 0);
            Grid.SetColumn(ImportarExportarMenu, 2);
            Grid.SetRow(BuscarBar, 0);
            Grid.SetColumn(BuscarBar, 4);
            Grid.SetColumnSpan(BuscarBar, 1);
            BuscarBar.HeightRequest = 38;
        }
    }

    protected override async void OnAppearing() { base.OnAppearing(); await CargarAsync(); }

    private async Task CargarAsync()
    {
        try
        {
            _articulos = await _db.GetArticulosAsync();
            AplicarBusqueda();
            await MostrarConfiguracionInicialAsync();
        }
        catch (Exception ex) { _logger.LogError(ex, "No se pudieron cargar los artículos."); await DisplayAlertAsync("Artículos", "No se pudieron cargar los artículos.", "Aceptar"); }
    }

    private void OnBuscarChanged(object? sender, TextChangedEventArgs e) => AplicarBusqueda();

    private async Task MostrarConfiguracionInicialAsync()
    {
        var usuarioId = _auth.CurrentUser?.IdFirebase;
        if (string.IsNullOrWhiteSpace(usuarioId) || _articulos.Count > 0) return;
        var clave = $"plantilla_inventario_configurada_{usuarioId}";
        if (Preferences.Default.ContainsKey(clave)) return;

        var giro = await AbrirSelectorGiroAsync();
        if (giro is null) return;
        await Navigation.PushModalAsync(new NavigationPage(new PlantillaInventarioPage(
            _db, _auth, _loggerFactory.CreateLogger<PlantillaInventarioPage>(), giro)));
    }

    private async Task<PlantillaInventarioService.GiroPlantilla?> AbrirSelectorGiroAsync()
    {
        var opciones = _plantillas.ObtenerGiros();
        var seleccion = await DisplayActionSheetAsync(
            "Selecciona el giro de tu negocio",
            "Cargar manualmente",
            null,
            opciones.Select(giro => giro.Nombre).ToArray());
        if (string.IsNullOrWhiteSpace(seleccion) || seleccion == "Cargar manualmente")
        {
            var usuarioId = _auth.CurrentUser?.IdFirebase;
            if (!string.IsNullOrWhiteSpace(usuarioId))
                Preferences.Default.Set($"plantilla_inventario_configurada_{usuarioId}", true);
            return null;
        }
        return opciones.FirstOrDefault(giro => giro.Nombre == seleccion);
    }

    private async void OnPlantillaClicked(object? sender, EventArgs e)
    {
        try
        {
            var giro = await AbrirSelectorGiroAsync();
            if (giro is null) return;
            await Navigation.PushModalAsync(new NavigationPage(new PlantillaInventarioPage(
                _db, _auth, _loggerFactory.CreateLogger<PlantillaInventarioPage>(), giro)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo abrir la plantilla de inventario.");
            await DisplayAlertAsync("Inventario", "No se pudo abrir la configuración inicial.", "Aceptar");
        }
    }

    private void AplicarBusqueda()
    {
        var texto = BuscarBar?.Text?.Trim() ?? string.Empty;
        Lista.ItemsSource = string.IsNullOrEmpty(texto) ? _articulos : _articulos.Where(a => a.Descripcion.Contains(texto, StringComparison.CurrentCultureIgnoreCase) || a.Codigo.Contains(texto, StringComparison.CurrentCultureIgnoreCase)).ToList();
    }

    private void OnMenuPointerEntered(object? sender, PointerEventArgs e) => ImportarExportarPopup.IsVisible = true;
    private void OnMenuPointerExited(object? sender, PointerEventArgs e) => ImportarExportarPopup.IsVisible = false;
    private void OnMenuClicked(object? sender, EventArgs e) => ImportarExportarPopup.IsVisible = !ImportarExportarPopup.IsVisible;

    private async void OnNuevoClicked(object? sender, EventArgs e) => await EditarAsync(null);
    private async void OnEditarFilaClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: Articulo articulo }) await EditarAsync(articulo);
    }
    private async void OnEliminarFilaClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: Articulo articulo }) await EliminarAsync(articulo);
    }

    private async Task EditarAsync(Articulo? original)
    {
        var codigo = await DisplayPromptAsync(original == null ? "Nuevo artículo" : "Editar artículo", "Código:", initialValue: original?.Codigo);
        if (codigo == null) return;
        var descripcion = await DisplayPromptAsync(original == null ? "Nuevo artículo" : "Editar artículo", "Descripción:", initialValue: original?.Descripcion);
        if (descripcion == null) return;
        var precioTexto = await DisplayPromptAsync("Precio", "Precio unitario:", initialValue: original?.Precio.ToString(System.Globalization.CultureInfo.InvariantCulture), keyboard: Keyboard.Numeric);
        if (precioTexto == null) return;
        if (!decimal.TryParse(precioTexto, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var precio))
        { await DisplayAlertAsync("Artículos", "El precio no es válido.", "Aceptar"); return; }
        var stockTexto = await DisplayPromptAsync("Inventario", "Cantidad en inventario:", initialValue: original?.Stock.ToString() ?? "0", keyboard: Keyboard.Numeric);
        if (stockTexto == null) return;
        if (!int.TryParse(stockTexto, out var stock)) { await DisplayAlertAsync("Artículos", "El inventario debe ser un número entero.", "Aceptar"); return; }
        var minimoTexto = await DisplayPromptAsync("Inventario mínimo", "Avisar cuando el stock llegue a:", initialValue: original?.StockMinimo.ToString() ?? "0", keyboard: Keyboard.Numeric);
        if (minimoTexto == null) return;
        if (!int.TryParse(minimoTexto, out var minimo) || minimo < 0) { await DisplayAlertAsync("Artículos", "El mínimo debe ser un entero no negativo.", "Aceptar"); return; }
        var costoTexto = await DisplayPromptAsync("Costo", "Último costo unitario de compra:", initialValue: original?.UltimoCosto.ToString(CultureInfo.InvariantCulture) ?? "0.00", keyboard: Keyboard.Numeric);
        if (costoTexto == null) return;
        if (!decimal.TryParse(costoTexto, NumberStyles.Number, CultureInfo.InvariantCulture, out var costo) || costo < 0) { await DisplayAlertAsync("Artículos", "El último costo debe ser un importe válido.", "Aceptar"); return; }
        var tipoBienServicio = await DisplayActionSheetAsync("Clasificación fiscal del artículo", "Cancelar", null, "Bienes", "Servicios", "Pendiente");
        if (tipoBienServicio is null or "Cancelar") return;
        var motivo = original is null ? string.Empty : await DisplayPromptAsync("Auditoría de producto", "Motivo del cambio (opcional):", maxLength: 500);
        if (motivo is null) return;
        try { await _db.GuardarArticuloAsync(new Articulo { Id = original?.Id ?? 0, Codigo = codigo.Trim(), Descripcion = descripcion.Trim(), Precio = precio, Itbis = original?.Itbis ?? 18m, Stock = stock, StockMinimo = minimo, UltimoCosto = costo, TipoBienServicio = tipoBienServicio }, _auth.CurrentUser?.IdFirebase ?? string.Empty, _auth.CurrentUser?.Nombre ?? string.Empty, motivo); await CargarAsync(); }
        catch (Exception ex) { _logger.LogError(ex, "No se pudo guardar el artículo."); await DisplayAlertAsync("Artículos", ex.Message, "Aceptar"); }
    }

    private async Task EliminarAsync(Articulo articulo)
    {
        try
        {
            if (!await DisplayAlertAsync("Eliminar artículo", $"¿Eliminar {articulo.Descripcion}?", "Eliminar", "Cancelar")) return;
            await _db.EliminarArticuloAsync(articulo.Id);
            await CargarAsync();
        }
        catch (Exception ex) { _logger.LogError(ex, "No se pudo eliminar el artículo."); await DisplayAlertAsync("Artículos", "No se pudo eliminar el artículo.", "Aceptar"); }
    }
    private async void OnExportarClicked(object? sender, EventArgs e)
    {
        ImportarExportarPopup.IsVisible = false;
        try
        {
            var filas = new List<string> { "Código,Descripción,Precio,ITBIS,Inventario,StockMínimo,ÚltimoCosto,TipoBienServicio" };
            filas.AddRange((await _db.GetArticulosAsync()).Select(articulo => string.Join(',',
                CampoCsv(articulo.Codigo), CampoCsv(articulo.Descripcion),
                articulo.Precio.ToString("0.00", CultureInfo.InvariantCulture),
                articulo.Itbis.ToString("0.##", CultureInfo.InvariantCulture),
                articulo.Stock.ToString(CultureInfo.InvariantCulture),
                articulo.StockMinimo.ToString(CultureInfo.InvariantCulture),
                articulo.UltimoCosto.ToString("0.00", CultureInfo.InvariantCulture),
                CampoCsv(articulo.TipoBienServicio))));
            var ruta = Path.Combine(FileSystem.CacheDirectory, $"articulos-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            await File.WriteAllTextAsync(ruta, string.Join(Environment.NewLine, filas), new UTF8Encoding(true));
            await Share.Default.RequestAsync(new ShareFileRequest("Exportar artículos CSV", new ShareFile(ruta)));
            EstadoLabel.Text = "CSV de artículos preparado para compartir o guardar.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudieron exportar los artículos.");
            EstadoLabel.Text = "No se pudieron exportar los artículos. Inténtalo de nuevo.";
        }
    }

    private async void OnImportarClicked(object? sender, EventArgs e)
    {
        ImportarExportarPopup.IsVisible = false;
        try
        {
            await Navigation.PushAsync(new ImportacionDatosPage(
                _db, _auth, new ImportacionDatosService(), _loggerFactory.CreateLogger<ImportacionDatosPage>()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo abrir la importación de datos.");
            EstadoLabel.Text = "No se pudo abrir la importación de datos.";
        }
    }

    private static string CampoCsv(string valor)
    {
        var contenido = valor.TrimStart();
        if (contenido.Length > 0 && contenido[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n') valor = "'" + valor;
        return "\"" + valor.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private async void OnVolverClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}
