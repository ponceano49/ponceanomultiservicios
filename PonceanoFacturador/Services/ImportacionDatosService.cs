using System.Globalization;
using System.Net.Mail;
using ClosedXML.Excel;
using PonceanoFacturador.Models;

namespace PonceanoFacturador.Services;

public enum TipoImportacionDatos
{
    Clientes,
    Productos
}

public sealed record FilaImportacion<T>(int NumeroFila, T? Registro, string Error, bool Duplicado)
{
    public bool Valida => Registro is not null && Error.Length == 0 && !Duplicado;
}

public sealed class VistaPreviaImportacion<T>
{
    public required TipoImportacionDatos Tipo { get; init; }
    public required string NombreArchivo { get; init; }
    public required IReadOnlyList<FilaImportacion<T>> Filas { get; init; }
    public int Validos => Filas.Count(fila => fila.Valida);
    public int ConError => Filas.Count(fila => !fila.Valida && !fila.Duplicado);
    public int Duplicados => Filas.Count(fila => fila.Duplicado);
}

public sealed class ImportacionDatosService
{
    private const int MaxFilas = 10_000;
    private const long MaxArchivoBytes = 10 * 1024 * 1024;
    private const int MaxTextoCelda = 1000;

    public async Task<VistaPreviaImportacion<Cliente>> AnalizarClientesAsync(
        Stream archivo, string nombreArchivo, IEnumerable<Cliente> existentes, CancellationToken cancellationToken = default)
    {
        var filas = await LeerTablaAsync(archivo, nombreArchivo, cancellationToken);
        var columnas = ResolverColumnas(filas[0], new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Nombre"] = ["Nombre", "Cliente", "Razón social", "Razon social"],
            ["RNC/Cédula"] = ["RNC/Cédula", "RNC/Cedula", "RNC", "Cédula", "Cedula"],
            ["Teléfono"] = ["Teléfono", "Telefono", "Móvil", "Movil"],
            ["Correo"] = ["Correo", "Email", "E-mail"],
            ["Dirección"] = ["Dirección", "Direccion"]
        }, ["Nombre"]);

        var clavesExistentes = existentes.Select(ClaveCliente).Where(clave => clave.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var resultados = new List<FilaImportacion<Cliente>>();
        for (var index = 1; index < filas.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var celdas = filas[index];
            if (celdas.All(string.IsNullOrWhiteSpace)) continue;
            var numero = index + 1;
            var nombre = Leer(celdas, columnas, "Nombre").Trim();
            var rnc = Leer(celdas, columnas, "RNC/Cédula").Trim();
            var telefono = Leer(celdas, columnas, "Teléfono").Trim();
            var correo = Leer(celdas, columnas, "Correo").Trim();
            var direccion = Leer(celdas, columnas, "Dirección").Trim();

            var error = ValidarLongitud(numero, ("Nombre", nombre, 250), ("RNC/Cédula", rnc, 20), ("Teléfono", telefono, 50), ("Correo", correo, 254), ("Dirección", direccion, 500));
            if (error.Length == 0 && nombre.Length == 0) error = $"Fila {numero}: Nombre es obligatorio.";
            if (error.Length == 0 && correo.Length > 0 && !MailAddress.TryCreate(correo, out _)) error = $"Fila {numero}: el correo no tiene un formato válido.";
            if (error.Length == 0 && rnc.Length > 0 && rnc.All(char.IsDigit) && rnc.Length is not (9 or 11)) error = $"Fila {numero}: RNC/Cédula numérico debe tener 9 o 11 dígitos.";
            if (error.Length > 0)
            {
                resultados.Add(new FilaImportacion<Cliente>(numero, null, error, false));
                continue;
            }

            var cliente = new Cliente
            {
                Nombre = nombre,
                RncCedula = rnc,
                Telefono = telefono,
                Correo = correo,
                Direccion = direccion,
                EsContribuyente = rnc.Length > 0
            };
            var clave = ClaveCliente(cliente);
            var duplicado = clave.Length > 0 && !clavesExistentes.Add(clave);
            resultados.Add(new FilaImportacion<Cliente>(numero, cliente, duplicado ? $"Fila {numero}: RNC/Cédula duplicado." : string.Empty, duplicado));
        }
        return new VistaPreviaImportacion<Cliente> { Tipo = TipoImportacionDatos.Clientes, NombreArchivo = Path.GetFileName(nombreArchivo), Filas = resultados };
    }

    public async Task<VistaPreviaImportacion<Articulo>> AnalizarProductosAsync(
        Stream archivo, string nombreArchivo, IEnumerable<Articulo> existentes, CancellationToken cancellationToken = default)
    {
        var filas = await LeerTablaAsync(archivo, nombreArchivo, cancellationToken);
        var columnas = ResolverColumnas(filas[0], new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Código"] = ["Código", "Codigo", "Code"],
            ["Descripción"] = ["Descripción", "Descripcion", "Nombre", "Producto"],
            ["Precio"] = ["Precio", "PrecioVenta", "Precio de venta"],
            ["ITBIS"] = ["ITBIS", "Itbis"],
            ["Inventario"] = ["Inventario", "Stock", "Existencia"],
            ["StockMínimo"] = ["StockMínimo", "StockMinimo", "Mínimo", "Minimo"],
            ["ÚltimoCosto"] = ["ÚltimoCosto", "UltimoCosto", "Costo", "PrecioCosto"],
            ["TipoBienServicio"] = ["TipoBienServicio", "Tipo", "Clasificación", "Clasificacion"]
        }, ["Código", "Descripción", "Precio", "ITBIS", "Inventario"]);

        var codigos = existentes.Select(item => item.Codigo.Trim()).Where(codigo => codigo.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var resultados = new List<FilaImportacion<Articulo>>();
        for (var index = 1; index < filas.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var celdas = filas[index];
            if (celdas.All(string.IsNullOrWhiteSpace)) continue;
            var numero = index + 1;
            var codigo = Leer(celdas, columnas, "Código").Trim();
            var descripcion = Leer(celdas, columnas, "Descripción").Trim();
            var error = ValidarLongitud(numero, ("Código", codigo, 50), ("Descripción", descripcion, 250));
            if (error.Length == 0 && codigo.Length == 0) error = $"Fila {numero}: Código es obligatorio.";
            if (error.Length == 0 && descripcion.Length == 0) error = $"Fila {numero}: Descripción es obligatoria.";

            var precioTexto = Leer(celdas, columnas, "Precio");
            var itbisTexto = Leer(celdas, columnas, "ITBIS");
            var stockTexto = Leer(celdas, columnas, "Inventario");
            var precio = 0m;
            var itbis = 0m;
            var stock = 0;
            if (error.Length == 0 && (!TryDecimal(precioTexto, out precio) || precio < 0)) error = $"Fila {numero}: Precio debe ser un importe no negativo.";
            if (error.Length == 0 && (!TryDecimal(itbisTexto, out itbis) || itbis is < 0 or > 100)) error = $"Fila {numero}: ITBIS debe estar entre 0 y 100.";
            if (error.Length == 0 && (!int.TryParse(stockTexto, NumberStyles.Integer, CultureInfo.InvariantCulture, out stock) || stock < 0)) error = $"Fila {numero}: Inventario debe ser un entero no negativo.";

            var minimoTexto = Leer(celdas, columnas, "StockMínimo");
            var minimo = 0;
            if (error.Length == 0 && minimoTexto.Length > 0 && (!int.TryParse(minimoTexto, NumberStyles.Integer, CultureInfo.InvariantCulture, out minimo) || minimo < 0))
                error = $"Fila {numero}: StockMínimo debe ser un entero no negativo.";
            var costoTexto = Leer(celdas, columnas, "ÚltimoCosto");
            var costo = 0m;
            if (error.Length == 0 && costoTexto.Length > 0 && (!TryDecimal(costoTexto, out costo) || costo < 0))
                error = $"Fila {numero}: ÚltimoCosto debe ser un importe no negativo.";
            var tipo = Leer(celdas, columnas, "TipoBienServicio").Trim();
            if (tipo.Length == 0) tipo = "Pendiente";
            if (error.Length == 0 && tipo is not ("Bienes" or "Servicios" or "Pendiente"))
                error = $"Fila {numero}: TipoBienServicio debe ser Bienes, Servicios o Pendiente.";
            if (error.Length > 0)
            {
                resultados.Add(new FilaImportacion<Articulo>(numero, null, error, false));
                continue;
            }

            var producto = new Articulo
            {
                Codigo = codigo,
                Descripcion = descripcion,
                Precio = precio,
                Itbis = itbis,
                Stock = stock,
                StockMinimo = minimo,
                UltimoCosto = costo,
                TipoBienServicio = tipo
            };
            var duplicado = !codigos.Add(codigo);
            resultados.Add(new FilaImportacion<Articulo>(numero, producto, duplicado ? $"Fila {numero}: Código duplicado." : string.Empty, duplicado));
        }
        return new VistaPreviaImportacion<Articulo> { Tipo = TipoImportacionDatos.Productos, NombreArchivo = Path.GetFileName(nombreArchivo), Filas = resultados };
    }

    public async Task<IReadOnlyList<List<string>>> LeerTablaAsync(Stream archivo, string nombreArchivo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(archivo);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreArchivo);
        await using var contenido = new MemoryStream();
        var buffer = new byte[81920];
        int bytesLeidos;
        long totalBytes = 0;
        while ((bytesLeidos = await archivo.ReadAsync(buffer, cancellationToken)) > 0)
        {
            totalBytes += bytesLeidos;
            if (totalBytes > MaxArchivoBytes) throw new InvalidOperationException("El archivo no puede superar 10 MB.");
            await contenido.WriteAsync(buffer.AsMemory(0, bytesLeidos), cancellationToken);
        }
        contenido.Position = 0;
        var extension = Path.GetExtension(nombreArchivo);
        List<List<string>> registros;
        if (extension.Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            using var reader = new StreamReader(contenido, System.Text.Encoding.UTF8, true, leaveOpen: true);
            var texto = await reader.ReadToEndAsync(cancellationToken);
            registros = ParsearCsv(texto);
        }
        else if (extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            using var libro = new XLWorkbook(contenido);
            var hoja = libro.Worksheets.FirstOrDefault() ?? throw new InvalidOperationException("El libro Excel no contiene hojas.");
            var rango = hoja.RangeUsed() ?? throw new InvalidOperationException("La hoja Excel está vacía.");
            var filasUsadas = rango.RowCount();
            var columnasUsadas = rango.ColumnCount();
            if (filasUsadas > MaxFilas + 1) throw new InvalidOperationException("El archivo no puede contener más de 10,000 registros.");
            registros = [];
            for (var row = rango.FirstRow().RowNumber(); row <= rango.LastRow().RowNumber(); row++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var celdas = new List<string>(columnasUsadas);
                for (var column = rango.FirstColumn().ColumnNumber(); column <= rango.LastColumn().ColumnNumber(); column++)
                {
                    var valor = hoja.Cell(row, column).GetFormattedString(CultureInfo.InvariantCulture).Trim();
                    if (valor.Length > MaxTextoCelda) throw new InvalidOperationException("Una celda de Excel supera el tamaño máximo permitido.");
                    celdas.Add(valor);
                }
                registros.Add(celdas);
            }
        }
        else throw new InvalidOperationException("El archivo debe ser CSV o Excel .xlsx.");

        if (registros.Count < 2) throw new InvalidOperationException("El archivo debe incluir encabezados y al menos un registro.");
        if (registros.Count > MaxFilas + 1) throw new InvalidOperationException("El archivo no puede contener más de 10,000 registros.");
        return registros;
    }

    public static List<List<string>> ParsearCsv(string contenido)
    {
        var delimitador = DetectarDelimitador(contenido);
        var registros = new List<List<string>>();
        var registro = new List<string>();
        var campo = new System.Text.StringBuilder();
        var entreComillas = false;
        for (var indice = 0; indice < contenido.Length; indice++)
        {
            var caracter = contenido[indice];
            if (entreComillas)
            {
                if (caracter == '"' && indice + 1 < contenido.Length && contenido[indice + 1] == '"')
                {
                    campo.Append('"');
                    indice++;
                }
                else if (caracter == '"') entreComillas = false;
                else campo.Append(caracter);
            }
            else if (caracter == '"') entreComillas = true;
            else if (caracter == delimitador)
            {
                registro.Add(campo.ToString());
                campo.Clear();
            }
            else if (caracter is '\r' or '\n')
            {
                registro.Add(campo.ToString());
                campo.Clear();
                if (registro.Any(valor => valor.Length > MaxTextoCelda)) throw new InvalidOperationException("Un campo CSV supera el tamaño máximo permitido.");
                registros.Add(registro);
                registro = [];
                if (caracter == '\r' && indice + 1 < contenido.Length && contenido[indice + 1] == '\n') indice++;
            }
            else campo.Append(caracter);
        }
        if (entreComillas) throw new InvalidOperationException("El CSV contiene un campo entre comillas sin cerrar.");
        if (campo.Length > 0 || registro.Count > 0)
        {
            registro.Add(campo.ToString());
            registros.Add(registro);
        }
        if (registros.Any(reg => reg.Any(valor => valor.Length > MaxTextoCelda))) throw new InvalidOperationException("Un campo CSV supera el tamaño máximo permitido.");
        return registros;
    }

    private static char DetectarDelimitador(string contenido)
    {
        var comas = 0;
        var puntosYComas = 0;
        var entreComillas = false;
        for (var index = 0; index < contenido.Length && contenido[index] is not ('\r' or '\n'); index++)
        {
            var caracter = contenido[index];
            if (caracter == '"')
            {
                if (entreComillas && index + 1 < contenido.Length && contenido[index + 1] == '"') index++;
                else entreComillas = !entreComillas;
            }
            else if (!entreComillas && caracter == ',') comas++;
            else if (!entreComillas && caracter == ';') puntosYComas++;
        }
        return puntosYComas > comas ? ';' : ',';
    }

    public static IReadOnlyDictionary<string, int> ResolverColumnas(IReadOnlyList<string> encabezados, IReadOnlyDictionary<string, string[]> aliases, string[] requeridas)
    {
        var columnas = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < encabezados.Count; index++)
        {
            var encabezado = encabezados[index].Trim().TrimStart('\uFEFF');
            var canonico = aliases.FirstOrDefault(par => par.Value.Contains(encabezado, StringComparer.OrdinalIgnoreCase)).Key;
            if (canonico is null) continue;
            if (!columnas.TryAdd(canonico, index)) throw new InvalidOperationException($"El archivo contiene más de una columna equivalente a {canonico}.");
        }
        var faltantes = requeridas.Where(requerida => !columnas.ContainsKey(requerida)).ToArray();
        if (faltantes.Length > 0) throw new InvalidOperationException("Faltan columnas requeridas: " + string.Join(", ", faltantes));
        return columnas;
    }

    private static string Leer(IReadOnlyList<string> fila, IReadOnlyDictionary<string, int> columnas, string nombre) =>
        columnas.TryGetValue(nombre, out var indice) && indice < fila.Count ? fila[indice].Trim() : string.Empty;

    private static string ClaveCliente(Cliente cliente) =>
        new string(cliente.RncCedula.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static string ValidarLongitud(int numero, params (string Campo, string Valor, int Maximo)[] campos)
    {
        foreach (var (campo, valor, maximo) in campos)
            if (valor.Length > maximo) return $"Fila {numero}: {campo} supera {maximo} caracteres.";
        return string.Empty;
    }

    private static bool TryDecimal(string texto, out decimal valor)
    {
        texto = texto.Trim();
        var ultimoPunto = texto.LastIndexOf('.');
        var ultimaComa = texto.LastIndexOf(',');
        if (ultimoPunto >= 0 && ultimaComa >= 0)
        {
            var separadorDecimal = ultimoPunto > ultimaComa ? '.' : ',';
            var separadorMiles = separadorDecimal == '.' ? ',' : '.';
            texto = texto.Replace(separadorMiles.ToString(), string.Empty, StringComparison.Ordinal);
            if (separadorDecimal == ',') texto = texto.Replace(',', '.');
        }
        else if (ultimaComa >= 0)
            texto = texto.Replace(',', '.');

        return decimal.TryParse(texto, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
            CultureInfo.InvariantCulture, out valor);
    }
}
