using PonceanoFacturador.Models;
using PonceanoFacturador.Services;
using SQLite;

var path = Path.Combine(Path.GetTempPath(), $"ponceano-rrhh-test-{Guid.NewGuid():N}.db3");
try
{
    var db = new DatabaseService(path);
    const string usuario = "empresa-prueba";
    const string otroUsuario = "otra-empresa";
    var empleado = new Empleado
    {
        UsuarioId = usuario,
        NombreCompleto = "Empleado de prueba",
        Cedula = "00112345678",
        Cargo = "Contador",
        Departamento = "Administración",
        FechaIngreso = DateTime.Today,
        SueldoBase = 42500.75m,
        FechaNacimiento = new DateTime(1990, 5, 10),
        EstadoCivil = "Casado",
        GrupoSanguineo = "O+",
        PersonasCargo = 2,
        NombreContactoEmergencia = "Ana Pérez",
        ParentescoEmergencia = "Hermana",
        TelefonoEmergencia = "8095550101",
        FechaSalida = null,
        RegimenPago = "Quincenal",
        BancoNombre = "Banco Popular",
        NumeroCuentaBancaria = "1234567890",
        AfpNumeroAfiliacion = "AFP-001",
        SfsNombre = "ARS Humano",
        SfsNumeroAfiliacion = "SFS-001",
        Observaciones = "Ficha ampliada de prueba"
    };

    await db.GuardarEmpleadoAsync(empleado, usuario);
    var resultado = await db.BuscarEmpleadosAsync(usuario, "conta");
    Check(resultado.Count == 1 && resultado[0].Id == empleado.Id && resultado[0].SueldoBase == 42500.75m, "alta, búsqueda y persistencia exacta del sueldo");
    Check(resultado[0].EstadoCivil == "Casado" && resultado[0].GrupoSanguineo == "O+" && resultado[0].PersonasCargo == 2 && resultado[0].RegimenPago == "Quincenal" && resultado[0].Observaciones == "Ficha ampliada de prueba", "persistencia de datos personales, laborales, bancarios y observaciones ampliados");
    Check((await db.BuscarEmpleadosAsync(otroUsuario)).Count == 0, "aislamiento de fichas entre cuentas");

    var duplicado = new Empleado { UsuarioId = usuario, NombreCompleto = "Duplicado", Cedula = empleado.Cedula, Cargo = "Auxiliar" };
    try
    {
        await db.GuardarEmpleadoAsync(duplicado, usuario);
        throw new Exception("Se aceptó una cédula duplicada en la misma cuenta.");
    }
    catch (InvalidOperationException ex) when (ex.Message.Contains("cédula", StringComparison.OrdinalIgnoreCase)) { }

    var mismaCedulaOtraCuenta = new Empleado { UsuarioId = otroUsuario, NombreCompleto = "Otra cuenta", Cedula = empleado.Cedula, Cargo = "Auxiliar" };
    await db.GuardarEmpleadoAsync(mismaCedulaOtraCuenta, otroUsuario);
    empleado.Estado = "Suspendido";
    empleado.SueldoBase = 44000m;
    await db.GuardarEmpleadoAsync(empleado, usuario);
    Check((await db.BuscarEmpleadosAsync(usuario)).Single(item => item.Id == empleado.Id).Estado == "Suspendido", "actualización de la ficha");

    var adjunto = new DocumentoEmpleado
    {
        UsuarioId = usuario,
        EmpleadoId = empleado.Id,
        NombreArchivo = "contrato.pdf",
        RutaArchivo = "RecursosHumanos/Empleados/contrato.pdf",
        TipoContenido = "application/pdf",
        TamanoBytes = 512
    };
    await db.GuardarDocumentoEmpleadoAsync(adjunto, usuario);
    Check((await db.GetDocumentosEmpleadoAsync(empleado.Id, usuario)).Single().NombreArchivo == "contrato.pdf", "asociación de documento a la ficha");
    Check((await db.GetDocumentosEmpleadoAsync(empleado.Id, otroUsuario)).Count == 0, "aislamiento de adjuntos entre cuentas");
    Check(await db.EliminarDocumentoEmpleadoAsync(adjunto.Id, usuario) == 1, "eliminación de adjunto");

    var horario = new HorarioEmpleado
    {
        UsuarioId = usuario,
        EmpleadoId = empleado.Id,
        DiaSemana = (int)DateTime.Today.DayOfWeek,
        HoraEntrada = "08:00",
        HoraSalida = "17:00",
        MinutosDescanso = 60
    };
    await db.GuardarHorarioEmpleadoAsync(horario, usuario);
    Check((await db.GetHorariosEmpleadoAsync(empleado.Id, usuario)).Single().HoraEntrada == "08:00", "guardar horario semanal");
    var fechaLocal = DateTime.Today;
    var entradaUtc = new DateTime(fechaLocal.Year, fechaLocal.Month, fechaLocal.Day, 8, 10, 0, DateTimeKind.Local).ToUniversalTime();
    var salidaUtc = new DateTime(fechaLocal.Year, fechaLocal.Month, fechaLocal.Day, 17, 20, 0, DateTimeKind.Local).ToUniversalTime();
    await db.RegistrarEntradaAsync(empleado.Id, usuario, entradaUtc);
    await db.RegistrarSalidaAsync(empleado.Id, usuario, salidaUtc);
    var asistencia = (await db.GetRegistrosAsistenciaAsync(usuario, fechaLocal, fechaLocal, "Administración")).Single();
    Check(asistencia.MinutosTarde == 10 && asistencia.MinutosTrabajados == 490 && asistencia.MinutosExtra == 10, "cálculo de tardanza, horas y tiempo extra según horario");
    var diaIncidencia = fechaLocal.AddDays(-1);
    await db.RegistrarIncidenciaAsistenciaAsync(empleado.Id, usuario, diaIncidencia, "Permiso", "Cita médica");
    Check((await db.GetRegistrosAsistenciaAsync(usuario, diaIncidencia, diaIncidencia)).Single().Estado == "Permiso", "registro de permiso");
    Check((await db.GetRegistrosAsistenciaAsync(otroUsuario, fechaLocal, fechaLocal)).Count == 0, "reporte de asistencia aislado por cuenta");

    var parametros = ConfiguracionNomina.CrearValoresIniciales();
    Check(CalculadoraNomina.CalcularIsr(34674m, parametros) == 0m, "ISR exento hasta el primer límite");
    Check(CalculadoraNomina.CalcularIsr(52011m, parametros) == 2600.55m, "ISR en el límite del segundo tramo");
    Check(CalculadoraNomina.CalcularIsr(72233m, parametros) == 6644.95m, "ISR en el límite del tercer tramo");
    Check(CalculadoraNomina.CalcularIsr(80000m, parametros) == 8586.70m, "ISR marginal del tramo superior");

    var nominaEmpleado = new Empleado
    {
        UsuarioId = usuario,
        NombreCompleto = "Empleado nómina",
        Cedula = "00212345678",
        Cargo = "Analista",
        FechaIngreso = DateTime.Today.AddMonths(-3),
        SueldoBase = 60000m,
        CategoriaSalarioMinimo = Empleado.CategoriaGeneral,
        Estado = "Activo"
    };
    await db.GuardarEmpleadoAsync(nominaEmpleado, usuario);
    var entradaNomina = new EntradaNomina
    {
        DiasPagados = 30,
        HorasExtraOrdinarias = 10m,
        HorasExtraFeriado = 2m,
        HorasNocturnas = 4m,
        Bonificaciones = 1000m,
        Comisiones = 500m,
        Incentivos = 250m,
        DeduccionPrestamo = 1000m,
        DeduccionAdelanto = 500m,
        OtrasDeducciones = 200m
    };
    var calculo = CalculadoraNomina.Calcular(nominaEmpleado, entradaNomina, parametros);
    var horaEsperada = 60000m / 23.83m / 8m;
    Check(calculo.ValorHoraOrdinaria == CalculadoraNomina.Redondear(horaEsperada, 4), "fórmula de valor hora mensual");
    Check(calculo.PagoHorasExtraOrdinarias == CalculadoraNomina.Redondear(horaEsperada * 10m * 1.35m), "recargo de 35% por horas ordinarias");
    Check(calculo.PagoHorasExtraFeriado == CalculadoraNomina.Redondear(horaEsperada * 2m * 2m), "recargo de 100% por horas feriado");
    Check(calculo.RecargoNocturno == CalculadoraNomina.Redondear(horaEsperada * 4m * 0.15m), "recargo nocturno del 15%");
    Check(calculo.AporteSfsEmpleado == CalculadoraNomina.Redondear(calculo.BaseCotizacion * 0.0304m), "SFS empleado sobre base topada");
    Check(calculo.AporteAfpEmpleado == CalculadoraNomina.Redondear(calculo.BaseCotizacion * 0.0287m), "AFP empleado sobre base topada");
    Check(calculo.BaseIsr == calculo.TotalBruto - calculo.AporteSfsEmpleado - calculo.AporteAfpEmpleado, "ISR sobre bruto menos SFS y AFP del empleado");
    Check(calculo.TotalDeducciones == calculo.AporteSfsEmpleado + calculo.AporteAfpEmpleado + calculo.RetencionIsr + 1700m, "total de deducciones");
    Check(calculo.NetoPagar == calculo.TotalBruto - calculo.TotalDeducciones, "neto a pagar");
    Check(calculo.CostoTotalEmpleador == calculo.TotalBruto + calculo.AporteSfsEmpleador + calculo.AporteAfpEmpleador + calculo.AporteInfotepEmpleador, "costo patronal separado del neto");
    Check(calculo.DiasVacacionesAcumulados == 1.25m && calculo.RegaliaProporcionalInformativa == CalculadoraNomina.Redondear(calculo.TotalBruto / 12m), "provisiones informativas de vacaciones y regalía");

    var salarioZona = new Empleado { CategoriaSalarioMinimo = Empleado.CategoriaZonaFranca, SueldoBase = 13950m };
    Check(CalculadoraNomina.Calcular(salarioZona, new EntradaNomina { DiasPagados = 15 }, parametros).SueldoProporcional == 6975m, "salario mínimo de zona franca proporcional");
    var salarioBajo = new Empleado { CategoriaSalarioMinimo = Empleado.CategoriaGeneral, SueldoBase = 14000m };
    await ExpectInvalidOperationAsync(() => Task.Run(() => CalculadoraNomina.Calcular(salarioBajo, new EntradaNomina(), parametros)), "rechaza salario inferior al mínimo configurado");
    await ExpectInvalidOperationAsync(() => Task.Run(() => CalculadoraNomina.Calcular(nominaEmpleado, new EntradaNomina { DeduccionPrestamo = 100000m }, parametros)), "rechaza deducciones superiores al bruto");

    await db.GuardarConfiguracionNominaAsync(usuario, parametros);
    Check((await db.ObtenerConfiguracionNominaAsync(usuario)).AfpEmpleadoPorcentaje == 2.87m, "guardar y recuperar parámetros editables por cuenta");
    Check((await db.ObtenerConfiguracionNominaAsync(otroUsuario)).AfpEmpleadoPorcentaje == 2.87m, "parámetros predeterminados aislados por cuenta");
    parametros.AfpEmpleadoPorcentaje = 3.10m;
    var recibo = new ReciboNomina
    {
        UsuarioId = usuario,
        EmpleadoId = nominaEmpleado.Id,
        Anio = DateTime.Today.Year,
        Mes = DateTime.Today.Month,
        DetalleJson = System.Text.Json.JsonSerializer.Serialize(calculo),
        ConfiguracionJson = System.Text.Json.JsonSerializer.Serialize(parametros)
    };
    await db.GuardarReciboNominaAsync(recibo, usuario);
    var reciboGuardado = await db.GetReciboNominaAsync(recibo.Id, usuario);
    Check(reciboGuardado?.Resultado.NetoPagar == calculo.NetoPagar, "persistencia del desglose histórico del recibo");
    Check(await db.GetReciboNominaAsync(recibo.Id, otroUsuario) is null, "recibos aislados por cuenta");
    await ExpectInvalidOperationAsync(() => db.GuardarReciboNominaAsync(new ReciboNomina
    {
        UsuarioId = usuario,
        EmpleadoId = nominaEmpleado.Id,
        Anio = DateTime.Today.Year,
        Mes = DateTime.Today.Month,
        DetalleJson = System.Text.Json.JsonSerializer.Serialize(calculo),
        ConfiguracionJson = System.Text.Json.JsonSerializer.Serialize(parametros)
    }, usuario), "evita duplicar el recibo del mismo empleado y período");

    var plantilla = new List<PlantillaProducto>
    {
        new() { Codigo = "COL-001", Nombre = "Arroz 5 lb", Categoria = "Alimentos", PrecioVenta = 275m, PrecioCosto = 220m },
        new() { Codigo = "COL-002", Nombre = "Aceite vegetal", Categoria = "Alimentos", PrecioVenta = 350m, PrecioCosto = 280m }
    };
    var aplicados = await db.AplicarPlantillaInventarioAsync(usuario, "Empresa de prueba", "COLMADO", "Colmado", plantilla);
    Check(aplicados == 2, "aplicar una plantilla de giro creando artículos nuevos");
    Check((await db.ObtenerPlantillasProductoAsync(usuario, "COLMADO")).Count == 2, "persistir productos de plantilla por usuario y giro");
    Check((await db.ObtenerGiroComercialAsync(usuario))?.CodigoGiro == "COLMADO", "guardar el giro comercial seleccionado");
    Check((await db.ObtenerGiroComercialAsync(otroUsuario)) is null, "aislar la configuración del giro entre cuentas");

    var importador = new ImportacionDatosService();
    const string clientesCsv = "Nombre;RNC/Cédula;Teléfono;Correo;Dirección\nCliente importado;101234567;8095551234;cliente@example.com;Santo Domingo\nCliente duplicado;101-234-567;8095550000;;Santiago\n;102345678;;;;";
    await using var clientesStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(clientesCsv));
    var vistaClientes = await importador.AnalizarClientesAsync(clientesStream, "clientes.csv", await db.GetAllClientesAsync());
    Check(vistaClientes.Validos == 1 && vistaClientes.Duplicados == 1 && vistaClientes.ConError == 1, "validación previa de clientes, duplicados y errores CSV con separador punto y coma");
    var clientesValidos = vistaClientes.Filas.Where(fila => fila.Valida).Select(fila => fila.Registro!).ToList();
    Check(await db.ImportarClientesAsync(usuario, vistaClientes.NombreArchivo, clientesValidos, vistaClientes.ConError, vistaClientes.Duplicados) == 1, "importar lote válido de clientes");
    Check((await db.GetAllClientesAsync()).Any(cliente => cliente.RncCedula == "101234567"), "persistir cliente importado");

    const string productosCsv = "Código;Descripción;Precio;ITBIS;Inventario;StockMínimo;ÚltimoCosto;TipoBienServicio\nIMP-001;Producto de prueba;125,50;18;8;2;70,00;Bienes\nIMP-001;Duplicado;150;18;1;0;80;Bienes\n;Sin código;100;18;1;0;0;Bienes";
    await using var productosStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(productosCsv));
    var vistaProductos = await importador.AnalizarProductosAsync(productosStream, "productos.csv", await db.GetArticulosAsync());
    Check(vistaProductos.Validos == 1 && vistaProductos.Duplicados == 1 && vistaProductos.ConError == 1, "validación previa de productos y detección de códigos duplicados");
    var productosValidos = vistaProductos.Filas.Where(fila => fila.Valida).Select(fila => fila.Registro!).ToList();
    Check(await db.ImportarArticulosAsync(usuario, vistaProductos.NombreArchivo, productosValidos, vistaProductos.ConError, vistaProductos.Duplicados) == 1, "importar lote válido de productos");
    Check((await db.GetArticulosAsync()).Any(articulo => articulo.Codigo == "IMP-001" && articulo.Precio == 125.50m), "persistir producto importado con precio exacto");
    var importaciones = await db.ObtenerHistorialImportacionesAsync(usuario);
    Check(importaciones.Count == 2 && importaciones.All(item => item.RegistrosImportados == 1), "guardar historial de importación por cuenta");
    Check((await db.ObtenerHistorialImportacionesAsync(otroUsuario)).Count == 0, "aislar el historial de importaciones entre cuentas");

    using var libroPrueba = new ClosedXML.Excel.XLWorkbook();
    var hojaPrueba = libroPrueba.Worksheets.Add("Productos");
    hojaPrueba.Cell(1, 1).Value = "Código";
    hojaPrueba.Cell(1, 2).Value = "Descripción";
    hojaPrueba.Cell(1, 3).Value = "Precio";
    hojaPrueba.Cell(1, 4).Value = "ITBIS";
    hojaPrueba.Cell(1, 5).Value = "Inventario";
    hojaPrueba.Cell(2, 1).Value = "XLS-001";
    hojaPrueba.Cell(2, 2).Value = "Producto Excel";
    hojaPrueba.Cell(2, 3).Value = 399.95;
    hojaPrueba.Cell(2, 4).Value = 18;
    hojaPrueba.Cell(2, 5).Value = 5;
    await using var excelStream = new MemoryStream();
    libroPrueba.SaveAs(excelStream);
    excelStream.Position = 0;
    var vistaExcel = await importador.AnalizarProductosAsync(excelStream, "productos.xlsx", await db.GetArticulosAsync());
    Check(vistaExcel.Validos == 1 && vistaExcel.Filas.Single().Registro?.Precio == 399.95m, "leer y validar archivo Excel XLSX");

    Console.WriteLine("RecursosHumanosChecks: pruebas superadas.");
}
finally
{
    SQLiteAsyncConnection.ResetPool();
    if (File.Exists(path)) File.Delete(path);
}

static async Task ExpectInvalidOperationAsync(Func<Task> operacion, string mensaje)
{
    try
    {
        await operacion();
    }
    catch (InvalidOperationException)
    {
        return;
    }
    throw new Exception(mensaje);
}

static void Check(bool valido, string mensaje)
{
    if (!valido) throw new Exception(mensaje);
}
