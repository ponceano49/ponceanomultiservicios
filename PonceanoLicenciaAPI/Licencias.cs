using System.Collections.Concurrent;
using System.Net.Mail;

namespace PonceanoLicenciaAPI;

public sealed record Licencia(int Id, string CorreoUsuario, string EstadoLicencia, DateTimeOffset FechaVencimiento, string? CodigoTransaccionPago, string? TipoPlan = null, int? DuracionMeses = null);
public sealed record ActivacionManual(string? CorreoUsuario, string? FechaVencimiento, string? CodigoTransaccionPago, string? TipoPlan = null, int? DuracionMeses = null);

public static class Correo
{
    public static bool TryNormalizar(string? valor, out string correo)
    {
        correo = valor?.Trim() ?? string.Empty;
        if (correo.Length is 0 or > 254 || !MailAddress.TryCreate(correo, out var direccion) ||
            !string.Equals(direccion.Address, correo, StringComparison.OrdinalIgnoreCase))
            return false;
        correo = correo.ToLowerInvariant();
        return true;
    }
}

public interface ILicenciaRepository
{
    Task<Licencia?> BuscarAsync(string correo, CancellationToken cancellationToken);
    Task<Licencia> ActivarAsync(string correo, DateTimeOffset vencimiento, string codigo, CancellationToken cancellationToken);
}

public sealed record SolicitudTransferencia(string? NombreCompleto, string? Cedula, string? Telefono, string? NumeroConfirmacion, string? TipoPlan, int DuracionMeses);
public sealed record ResolucionTransferencia(bool Aprobar);
public sealed record SolicitudTransferenciaAdmin(Guid Id, string Correo, string NombreCompleto, string Cedula, string Telefono, string NumeroConfirmacion, string TipoPlan, int DuracionMeses, DateTimeOffset CreadaUtc, string Estado);
public sealed record LicenciaAdmin(int Id, string Correo, string Telefono, string Estado, DateTimeOffset Vencimiento, string? TipoPlan, int? DuracionMeses);
public sealed record ReporteLicencias(IReadOnlyList<LicenciaAdmin> Vigentes, IReadOnlyList<LicenciaAdmin> PorVencer, IReadOnlyList<LicenciaAdmin> Vencidas);

public interface IAdministracionLicenciasStore
{
    Task<Guid> CrearSolicitudTransferenciaAsync(string uid, string correo, SolicitudTransferencia solicitud, CancellationToken cancellationToken);
    Task<IReadOnlyList<SolicitudTransferenciaAdmin>> ListarSolicitudesTransferenciaAsync(CancellationToken cancellationToken);
    Task<Licencia?> ResolverSolicitudTransferenciaAsync(Guid id, bool aprobar, CancellationToken cancellationToken);
    Task<ReporteLicencias> ObtenerReporteAsync(CancellationToken cancellationToken);
}

public static class CatalogoLicencias
{
    public static bool EsPlanValido(string? plan) => plan is "Lite" or "Intermedio" or "Avanzado";
    public static bool EsDuracionValida(int meses) => meses is 1 or 3 or 6 or 12;
}

public sealed class TransaccionDuplicadaException : Exception;
public sealed class SolicitudDuplicadaException : Exception;
public sealed class SolicitudNoEncontradaException : Exception;
public sealed class UsuarioLicenciaConflictoException : Exception;

// Sustituir este repositorio por una implementación transaccional de base de datos antes de producción.
public sealed class LicenciaRepositoryMemoria : ILicenciaRepository
{
    private readonly ConcurrentDictionary<string, Licencia> _licencias = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Licencia> _transacciones = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private int _ultimoId;

    public Task<Licencia?> BuscarAsync(string correo, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _licencias.TryGetValue(correo, out var licencia);
        return Task.FromResult(licencia);
    }

    public Task<Licencia> ActivarAsync(string correo, DateTimeOffset vencimiento, string codigo, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            if (_transacciones.TryGetValue(codigo, out var transaccion))
            {
                if (transaccion.CorreoUsuario == correo && transaccion.FechaVencimiento == vencimiento.ToUniversalTime())
                    return Task.FromResult(transaccion);
                throw new TransaccionDuplicadaException();
            }
            _licencias.TryGetValue(correo, out var anterior);
            var licencia = new Licencia(anterior?.Id ?? ++_ultimoId, correo, "Activo", vencimiento.ToUniversalTime(), codigo);
            _licencias[correo] = licencia;
            _transacciones[codigo] = licencia;
            return Task.FromResult(licencia);
        }
    }
}
