using System.Globalization;
using Microsoft.Extensions.Logging;
using PonceanoFacturador.Models;
using PonceanoFacturador.Services;

namespace PonceanoFacturador.Views;

public sealed class PlantillaInventarioPage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    private readonly ILogger<PlantillaInventarioPage> _logger;
    private readonly PlantillaInventarioService.GiroPlantilla _giro;
    private readonly VerticalStackLayout _filas = new() { Spacing = 8 };
    private readonly List<(Entry Codigo, Entry Nombre, Entry Categoria, Entry Venta, Entry Costo, Grid Fila)> _controles = [];
    private readonly Button _confirmar = new()
    {
        Text = "Confirmar y cargar",
        BackgroundColor = Color.FromArgb("#55B85B"),
        TextColor = Colors.White,
        FontAttributes = FontAttributes.Bold
    };

    public PlantillaInventarioPage(DatabaseService db, AuthService auth, ILogger<PlantillaInventarioPage> logger, PlantillaInventarioService.GiroPlantilla giro)
    {
        _db = db;
        _auth = auth;
        _logger = logger;
        _giro = giro;
        Title = $"Plantilla — {_giro.Nombre}";
        BackgroundColor = Colors.White;

        var contenido = new VerticalStackLayout { Padding = 18, Spacing = 12, MaximumWidthRequest = 900, HorizontalOptions = LayoutOptions.Center };
        contenido.Children.Add(new Label
        {
            Text = $"Productos sugeridos para {_giro.Nombre}",
            FontSize = 24,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#425A70")
        });
        contenido.Children.Add(new Label
        {
            Text = "Edita, agrega o elimina productos antes de confirmar. Los productos existentes no se duplican por código.",
            FontSize = 12,
            TextColor = Color.FromArgb("#718096")
        });

        foreach (var producto in giro.Productos)
            AgregarFila(producto);

        var agregar = new Button { Text = "+ Agregar producto", BackgroundColor = Color.FromArgb("#378BC5"), TextColor = Colors.White };
        agregar.Clicked += (_, _) => AgregarFila(new PlantillaProducto { GiroCodigo = giro.Codigo });
        contenido.Children.Add(agregar);
        contenido.Children.Add(_filas);

        var mensaje = new Label { TextColor = Color.FromArgb("#C0392B"), FontSize = 13 };
        contenido.Children.Add(mensaje);

        var cancelar = new Button { Text = "Cancelar" };
        cancelar.Clicked += async (_, _) => await Navigation.PopModalAsync();
        _confirmar.Clicked += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_auth.CurrentUser?.IdFirebase))
            {
                mensaje.Text = "Inicia sesión antes de cargar la plantilla.";
                return;
            }

            var productos = new List<PlantillaProducto>();
            var codigos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (codigo, nombre, categoria, venta, costo, _) in _controles)
            {
                var codigoTexto = codigo.Text?.Trim() ?? string.Empty;
                var nombreTexto = nombre.Text?.Trim() ?? string.Empty;
                if (codigoTexto.Length == 0 && nombreTexto.Length == 0) continue;
                if (codigoTexto.Length == 0 || nombreTexto.Length == 0)
                {
                    mensaje.Text = "Cada producto debe tener código y nombre.";
                    return;
                }
                if (!codigos.Add(codigoTexto))
                {
                    mensaje.Text = $"El código {codigoTexto} está repetido en la plantilla.";
                    return;
                }
                if ((!decimal.TryParse(venta.Text?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var ventaMonto) &&
                    !decimal.TryParse(venta.Text?.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out ventaMonto)) || ventaMonto < 0)
                {
                    mensaje.Text = $"El precio de venta de {nombreTexto} no es válido.";
                    return;
                }
                if ((!decimal.TryParse(costo.Text?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var costoMonto) &&
                    !decimal.TryParse(costo.Text?.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out costoMonto)) || costoMonto < 0)
                {
                    mensaje.Text = $"El precio de costo de {nombreTexto} no es válido.";
                    return;
                }

                productos.Add(new PlantillaProducto
                {
                    Codigo = codigoTexto,
                    Nombre = nombreTexto,
                    Categoria = categoria.Text?.Trim() ?? string.Empty,
                    PrecioVenta = ventaMonto,
                    PrecioCosto = costoMonto,
                    GiroCodigo = giro.Codigo,
                    Confirmada = false
                });
            }

            if (productos.Count == 0)
            {
                mensaje.Text = "Agrega al menos un producto o cancela la configuración.";
                return;
            }

            try
            {
                _confirmar.IsEnabled = cancelar.IsEnabled = false;
                var usuario = _auth.CurrentUser!;
                var agregados = await _db.AplicarPlantillaInventarioAsync(usuario.IdFirebase, usuario.Nombre, giro.Codigo, giro.Nombre, productos);
                Preferences.Default.Set($"plantilla_inventario_configurada_{usuario.IdFirebase}", true);
                await DisplayAlertAsync("Inventario", $"Se cargaron {agregados} producto(s) nuevo(s).", "Aceptar");
                await Navigation.PopModalAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo aplicar la plantilla de inventario {Giro}.", giro.Codigo);
                mensaje.Text = ex is InvalidOperationException ? ex.Message : "No se pudo cargar la plantilla.";
            }
            finally
            {
                _confirmar.IsEnabled = cancelar.IsEnabled = true;
            }
        };

        var acciones = new HorizontalStackLayout { Spacing = 8, HorizontalOptions = LayoutOptions.End, Children = { cancelar, _confirmar } };
        contenido.Children.Add(acciones);
        Content = new ScrollView { Content = contenido };
    }

    private void AgregarFila(PlantillaProducto producto)
    {
        var fila = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new(GridLength.Star), new(GridLength.Star), new(GridLength.Star),
                new(110), new(110), new(42)
            },
            ColumnSpacing = 6
        };
        var codigo = new Entry { Text = producto.Codigo, Placeholder = "Código" };
        var nombre = new Entry { Text = producto.Nombre, Placeholder = "Nombre" };
        var categoria = new Entry { Text = producto.Categoria, Placeholder = "Categoría" };
        var venta = new Entry { Text = producto.PrecioVenta.ToString("0.00", CultureInfo.InvariantCulture), Placeholder = "Venta", Keyboard = Keyboard.Numeric };
        var costo = new Entry { Text = producto.PrecioCosto.ToString("0.00", CultureInfo.InvariantCulture), Placeholder = "Costo", Keyboard = Keyboard.Numeric };
        var eliminar = new Button { Text = "×", BackgroundColor = Color.FromArgb("#E44D4D"), TextColor = Colors.White, Padding = 0, WidthRequest = 42 };

        fila.Add(codigo, 0, 0);
        fila.Add(nombre, 1, 0);
        fila.Add(categoria, 2, 0);
        fila.Add(venta, 3, 0);
        fila.Add(costo, 4, 0);
        fila.Add(eliminar, 5, 0);
        _filas.Children.Add(fila);
        var control = (codigo, nombre, categoria, venta, costo, fila);
        _controles.Add(control);
        eliminar.Clicked += (_, _) =>
        {
            _controles.Remove(control);
            _filas.Children.Remove(fila);
        };
    }
}
