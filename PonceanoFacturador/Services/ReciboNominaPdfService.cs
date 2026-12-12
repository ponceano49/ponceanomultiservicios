using System.Globalization;
using System.Text.Json;
using PonceanoFacturador.Models;
using SkiaSharp;

namespace PonceanoFacturador.Services;

public sealed class ReciboNominaPdfService(DatabaseService db)
{
    private static readonly CultureInfo MonedaCultura = CultureInfo.GetCultureInfo("es-DO");
    private readonly DatabaseService _db = db ?? throw new ArgumentNullException(nameof(db));
    private sealed record LineaPdf(string Texto, decimal? Monto = null, bool Negrita = false, bool Encabezado = false);

    public async Task<string> CrearAsync(ReciboNomina recibo)
    {
        ArgumentNullException.ThrowIfNull(recibo);
        var resultado = recibo.Resultado;
        ConfiguracionNomina configuracion;
        try
        {
            configuracion = JsonSerializer.Deserialize<ConfiguracionNomina>(recibo.ConfiguracionJson)
                ?? throw new JsonException("La configuración histórica del recibo está vacía.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("No se pudo leer la configuración guardada junto al recibo.", ex);
        }

        var ajustes = await _db.ObtenerAjustesAsync(recibo.UsuarioId);
        var empresa = string.IsNullOrWhiteSpace(ajustes.NombreCompania) ? "Ponceano Facturador" : ajustes.NombreCompania.Trim();
        var lineas = CrearLineas(recibo, resultado, configuracion);
        using var fuenteStream = await FileSystem.OpenAppPackageFileAsync("pdf-opensans.ttf");
        using var negritaStream = await FileSystem.OpenAppPackageFileAsync("pdf-opensans-semibold.ttf");
        using var fuente = SKTypeface.FromStream(fuenteStream) ?? throw new InvalidOperationException("No se pudo cargar la fuente del recibo.");
        using var negrita = SKTypeface.FromStream(negritaStream) ?? throw new InvalidOperationException("No se pudo cargar la fuente del recibo.");
        using var salida = new MemoryStream();
        using (var documento = SKDocument.CreatePdf(salida) ?? throw new InvalidOperationException("No se pudo crear el recibo PDF."))
        {
            using (var canvas = new LienzoReciboNomina(documento, fuente, negrita))
            {
                canvas.Centrado(empresa, 16, true);
                if (!string.IsNullOrWhiteSpace(ajustes.RncCompania)) canvas.Centrado($"RNC: {ajustes.RncCompania}", 9);
                if (!string.IsNullOrWhiteSpace(ajustes.Telefonos)) canvas.Centrado(ajustes.Telefonos, 9);
                canvas.Centrado("RECIBO DE PAGO DE NÓMINA", 14, true);
                canvas.Linea();
                canvas.Texto($"Empleado: {recibo.EmpleadoNombre}", true);
                canvas.Texto($"Cédula: {recibo.EmpleadoCedula}");
                canvas.Texto($"Período: {recibo.Mes:D2}/{recibo.Anio} · Generado: {recibo.FechaGeneracionUtc.ToLocalTime():dd/MM/yyyy HH:mm}");
                canvas.Texto($"Días pagados: {resultado.DiasPagados} · Salario mensual: {Moneda(resultado.SueldoBaseMensual)}");
                canvas.Linea();
                foreach (var linea in lineas)
                {
                    if (linea.Encabezado) canvas.Linea();
                    canvas.Fila(linea.Texto, linea.Monto, linea.Negrita || linea.Encabezado);
                }
                canvas.Linea();
                canvas.Texto("Documento de cálculo generado con los parámetros guardados en el sistema. No constituye constancia de transferencia o recepción del pago.", false, 9);
            }
            documento.Close();
        }

        var ruta = Path.Combine(FileSystem.CacheDirectory, $"recibo-nomina-{recibo.Id:N}.pdf");
        await File.WriteAllBytesAsync(ruta, salida.ToArray());
        return ruta;
    }

    private static List<LineaPdf> CrearLineas(ReciboNomina recibo, ResultadoNomina resultado, ConfiguracionNomina configuracion)
    {
        var lineas = new List<LineaPdf> { new("INGRESOS", Encabezado: true) };
        foreach (var concepto in resultado.Conceptos.Where(item => item.Tipo == "Ingreso"))
            lineas.Add(new LineaPdf(concepto.Nombre, concepto.Monto));
        lineas.Add(new LineaPdf("Total bruto", resultado.TotalBruto, true));
        lineas.Add(new LineaPdf("DEDUCCIONES DEL EMPLEADO", Encabezado: true));
        lineas.Add(new LineaPdf($"Base SFS/AFP (tope {Moneda(configuracion.TopeCotizacionMensual)})", resultado.BaseCotizacion));
        lineas.Add(new LineaPdf($"SFS empleado ({configuracion.SfsEmpleadoPorcentaje:N2}%)", resultado.AporteSfsEmpleado));
        lineas.Add(new LineaPdf($"AFP empleado ({configuracion.AfpEmpleadoPorcentaje:N2}%)", resultado.AporteAfpEmpleado));
        lineas.Add(new LineaPdf($"ISR retenido (base mensual {Moneda(resultado.BaseIsr)})", resultado.RetencionIsr));
        foreach (var concepto in resultado.Conceptos.Where(item => item.Tipo == "Deducción" && item.Nombre is not ("SFS empleado" or "AFP empleado" or "ISR retenido")))
            lineas.Add(new LineaPdf(concepto.Nombre, concepto.Monto));
        lineas.Add(new LineaPdf("Total deducciones", resultado.TotalDeducciones, true));
        lineas.Add(new LineaPdf("NETO A PAGAR", resultado.NetoPagar, true));
        lineas.Add(new LineaPdf("COSTO DEL EMPLEADOR (informativo)", Encabezado: true));
        lineas.Add(new LineaPdf($"SFS empleador ({configuracion.SfsEmpleadorPorcentaje:N2}%)", resultado.AporteSfsEmpleador));
        lineas.Add(new LineaPdf($"AFP empleador ({configuracion.AfpEmpleadorPorcentaje:N2}%)", resultado.AporteAfpEmpleador));
        lineas.Add(new LineaPdf($"INFOTEP ({configuracion.InfotepEmpleadorPorcentaje:N2}%)", resultado.AporteInfotepEmpleador));
        lineas.Add(new LineaPdf("Costo total del empleador", resultado.CostoTotalEmpleador, true));
        lineas.Add(new LineaPdf("PROVISIONES INFORMATIVAS (no pagadas en este recibo)", Encabezado: true));
        lineas.Add(new LineaPdf("Vacaciones acumuladas del período (días)", resultado.DiasVacacionesAcumulados));
        lineas.Add(new LineaPdf("Regalía proporcional estimada del período", resultado.RegaliaProporcionalInformativa));
        lineas.Add(new LineaPdf($"Valor hora usado: {Moneda(resultado.ValorHoraOrdinaria)} · Días base: {configuracion.DiasLaboralesMensuales:N2} · Horas/día: {configuracion.HorasLaboralesDiarias:N2}"));
        return lineas;
    }

    private static string Moneda(decimal monto) => $"RD$ {monto.ToString("N2", MonedaCultura)}";

    private sealed class LienzoReciboNomina : IDisposable
    {
        private const float Ancho = 595, Alto = 842, Margen = 46, Pie = 50;
        private readonly SKDocument _documento;
        private readonly SKTypeface _fuente;
        private readonly SKTypeface _negrita;
        private readonly SKPaint _pintura = new() { IsAntialias = true, Color = SKColors.Black };
        private SKCanvas _canvas = null!;
        private float _y;

        public LienzoReciboNomina(SKDocument documento, SKTypeface fuente, SKTypeface negrita)
        {
            _documento = documento;
            _fuente = fuente;
            _negrita = negrita;
            NuevaPagina();
        }

        public void Centrado(string texto, float tamano, bool destacado = false)
        {
            using var fuente = new SKFont(destacado ? _negrita : _fuente, tamano);
            foreach (var linea in Partir(texto, fuente, Ancho - 2 * Margen))
            {
                AsegurarEspacio(fuente.Size + 5);
                _y += fuente.Size + 4;
                _canvas.DrawText(linea, (Ancho - fuente.MeasureText(linea)) / 2, _y, SKTextAlign.Left, fuente, _pintura);
            }
        }

        public void Texto(string texto, bool destacado = false, float tamano = 10)
        {
            using var fuente = new SKFont(destacado ? _negrita : _fuente, tamano);
            foreach (var linea in Partir(texto, fuente, Ancho - 2 * Margen))
            {
                AsegurarEspacio(fuente.Size + 5);
                _y += fuente.Size + 4;
                _canvas.DrawText(linea, Margen, _y, SKTextAlign.Left, fuente, _pintura);
            }
        }

        public void Fila(string etiqueta, decimal? monto, bool destacado)
        {
            using var fuente = new SKFont(destacado ? _negrita : _fuente, destacado ? 10 : 9);
            var valor = monto.HasValue ? Moneda(monto.Value) : string.Empty;
            var anchoValor = fuente.MeasureText(valor);
            var anchoEtiqueta = Ancho - 2 * Margen - anchoValor - 12;
            foreach (var linea in Partir(etiqueta, fuente, Math.Max(100, anchoEtiqueta)))
            {
                AsegurarEspacio(fuente.Size + 5);
                _y += fuente.Size + 4;
                _canvas.DrawText(linea, Margen, _y, SKTextAlign.Left, fuente, _pintura);
                if (linea == Partir(etiqueta, fuente, Math.Max(100, anchoEtiqueta)).LastOrDefault())
                    _canvas.DrawText(valor, Ancho - Margen - anchoValor, _y, SKTextAlign.Left, fuente, _pintura);
            }
        }

        public void Linea()
        {
            AsegurarEspacio(14);
            _y += 5;
            using var trazo = new SKPaint { Color = SKColors.Gray, StrokeWidth = 0.6f };
            _canvas.DrawLine(Margen, _y, Ancho - Margen, _y, trazo);
            _y += 5;
        }

        private void AsegurarEspacio(float alto)
        {
            if (_y + alto <= Alto - Pie) return;
            _documento.EndPage();
            NuevaPagina();
        }

        private void NuevaPagina()
        {
            _canvas = _documento.BeginPage(Ancho, Alto);
            _y = Margen;
        }

        private static IEnumerable<string> Partir(string texto, SKFont fuente, float ancho)
        {
            var linea = string.Empty;
            foreach (var palabra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidata = linea.Length == 0 ? palabra : $"{linea} {palabra}";
                if (linea.Length > 0 && fuente.MeasureText(candidata) > ancho)
                {
                    yield return linea;
                    linea = palabra;
                }
                else linea = candidata;
            }
            if (linea.Length > 0) yield return linea;
        }

        public void Dispose()
        {
            _documento.EndPage();
            _pintura.Dispose();
        }
    }
}
