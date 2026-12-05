using System.Text.Json;

namespace PonceanoFacturador.Services;

public sealed class LicenciaCacheSeguraService : ILicenciaCacheService
{
    private const string CacheKey = "ponceano_license_cache_v1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<LicenciaCacheRemota?> ObtenerAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = await SecureStorage.Default.GetAsync(CacheKey);
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(value)) return null;
        try
        {
            var cache = JsonSerializer.Deserialize<LicenciaCacheRemota>(value, JsonOptions)
                ?? throw new InvalidDataException("La caché segura de licencias está vacía.");
            if (string.IsNullOrWhiteSpace(cache.UsuarioId) || cache.Vencimiento <= cache.VerificadaUtc)
                throw new InvalidDataException("La caché segura de licencias no es válida.");
            return cache with { VerificadaUtc = cache.VerificadaUtc.ToUniversalTime(), Vencimiento = cache.Vencimiento.ToUniversalTime() };
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("No se pudo leer la caché segura de licencias.", ex);
        }
    }

    public async Task GuardarAsync(LicenciaCacheRemota cache, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentException.ThrowIfNullOrWhiteSpace(cache.UsuarioId);
        if (cache.Vencimiento <= cache.VerificadaUtc) throw new ArgumentException("La licencia debe vencer después de su verificación.", nameof(cache));
        cancellationToken.ThrowIfCancellationRequested();
        await SecureStorage.Default.SetAsync(CacheKey, JsonSerializer.Serialize(cache, JsonOptions));
        cancellationToken.ThrowIfCancellationRequested();
    }

    public Task LimpiarAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SecureStorage.Default.Remove(CacheKey);
        return Task.CompletedTask;
    }
}
