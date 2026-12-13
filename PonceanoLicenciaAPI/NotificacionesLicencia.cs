using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PonceanoLicenciaAPI;

public sealed record NotificacionLicencia(Guid Id, string Correo, string Tipo, DateTimeOffset Vencimiento);

public interface INotificacionesLicenciaStore
{
    Task PrepararNotificacionesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<NotificacionLicencia>> TomarPendientesAsync(int limite, CancellationToken cancellationToken);
    Task MarcarEnviadaAsync(Guid id, CancellationToken cancellationToken);
    Task ReintentarAsync(Guid id, CancellationToken cancellationToken);
}

public sealed class CorreoLicenciaSender(IConfiguration configuration) : ICorreoLicenciaSender
{
    public async Task EnviarAsync(NotificacionLicencia notificacion, CancellationToken cancellationToken)
    {
        var host = configuration["Email:SmtpHost"];
        var username = configuration["Email:SmtpUser"];
        var password = configuration["Email:SmtpPassword"];
        var from = configuration["Email:FromAddress"] ?? "ponceanomultiservicio@gmail.com";
        var portValue = configuration["Email:SmtpPort"] ?? "587";
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password) ||
            !Correo.TryNormalizar(from, out var fromAddress) ||
            !int.TryParse(portValue, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException("Configure Email__SmtpHost, Email__SmtpUser, Email__SmtpPassword y un Email__FromAddress válido; Email__SmtpPort debe ser un puerto entre 1 y 65535 (587 recomendado).");

        using var mail = CrearMensaje(configuration, notificacion);
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(username, password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15000
        };
        await client.SendMailAsync(mail, cancellationToken);
    }

    public static MailMessage CrearMensaje(IConfiguration configuration, NotificacionLicencia notificacion)
    {
        var from = configuration["Email:FromAddress"] ?? "ponceanomultiservicio@gmail.com";
        if (!Correo.TryNormalizar(from, out var fromAddress))
            throw new InvalidOperationException("Configure Email__FromAddress con un correo válido.");
        var (subject, message) = notificacion.Tipo switch
        {
            "Activada" => ("Licencia activada | PonceanoFacturador", "¡Tu licencia ha sido activada con éxito! Disfruta de PonceanoFacturador."),
            "PorVencer" => ("Tu licencia vence en 7 días | PonceanoFacturador", "Tu licencia vence en 7 días, renueva pronto para no perder el servicio."),
            "Vencida" => ("Licencia vencida | PonceanoFacturador", "Tu licencia ha vencido. Para volver a usar la aplicación debes renovar."),
            _ => throw new InvalidOperationException("El tipo de notificación de licencia no es válido.")
        };
        var safeMessage = WebUtility.HtmlEncode(message);
        var copia = configuration["Email:AdminCopyAddress"] ?? "ponceanofacturador@gmail.com";
        if (!Correo.TryNormalizar(copia, out var copiaAddress))
            throw new InvalidOperationException("Configure Email__AdminCopyAddress con un correo válido.");
        var mail = new MailMessage(new MailAddress(fromAddress, configuration["Email:FromName"] ?? "Ponceano Multiservicios"), new MailAddress(notificacion.Correo))
        {
            Subject = subject,
            Body = $"<html lang=\"es\"><body><p>{safeMessage}</p><p>Vencimiento de licencia: {notificacion.Vencimiento:dd/MM/yyyy}.</p></body></html>",
            IsBodyHtml = true
        };
        if (!string.Equals(notificacion.Correo, copiaAddress, StringComparison.OrdinalIgnoreCase))
            mail.Bcc.Add(copiaAddress);
        return mail;
    }
}

public interface ICorreoLicenciaSender
{
    Task EnviarAsync(NotificacionLicencia notificacion, CancellationToken cancellationToken);
}

public sealed class NotificacionesLicenciaWorker(IServiceScopeFactory scopeFactory, ILogger<NotificacionesLicenciaWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
        do
        {
            try
            {
                await ProcesarLoteAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (ex is Npgsql.NpgsqlException or InvalidOperationException)
            {
                logger.LogError("No se pudo procesar la cola de correos de licencia: {Tipo}.", ex.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcesarLoteAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<INotificacionesLicenciaStore>();
        var sender = scope.ServiceProvider.GetRequiredService<ICorreoLicenciaSender>();
        await store.PrepararNotificacionesAsync(cancellationToken);
        var pending = await store.TomarPendientesAsync(20, cancellationToken);
        foreach (var notification in pending)
        {
            try
            {
                await sender.EnviarAsync(notification, cancellationToken);
                await store.MarcarEnviadaAsync(notification.Id, cancellationToken);
            }
            catch (Exception ex) when (ex is SmtpException or InvalidOperationException or IOException or OperationCanceledException)
            {
                if (cancellationToken.IsCancellationRequested) throw;
                await store.ReintentarAsync(notification.Id, cancellationToken);
                logger.LogWarning("No se pudo enviar notificación de licencia {Tipo}; se reintentará. Error={Error}.", notification.Tipo, ex.GetType().Name);
            }
        }
    }
}
