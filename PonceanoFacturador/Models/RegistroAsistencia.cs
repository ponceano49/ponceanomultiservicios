using System.Globalization;
using SQLite;

namespace PonceanoFacturador.Models;

public class RegistroAsistencia
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed("IX_Asistencia_Usuario_Empleado_Fecha", 1, Unique = true)]
    public string UsuarioId { get; set; } = string.Empty;
    [Indexed("IX_Asistencia_Usuario_Empleado_Fecha", 2, Unique = true)]
    public Guid EmpleadoId { get; set; }
    [Indexed("IX_Asistencia_Usuario_Empleado_Fecha", 3, Unique = true)]
    public DateTime Fecha { get; set; }
    public DateTime? HoraEntradaUtc { get; set; }
    public DateTime? HoraSalidaUtc { get; set; }
    public int MinutosTrabajados { get; set; }
    public int MinutosTarde { get; set; }
    public int MinutosExtra { get; set; }
    public string Estado { get; set; } = "Presente";
    public string Observaciones { get; set; } = string.Empty;

    [Ignore]
    public string FechaVisual => Fecha.ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("es-DO"));
    [Ignore]
    public string EntradaVisual => HoraEntradaUtc?.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture) ?? "—";
    [Ignore]
    public string SalidaVisual => HoraSalidaUtc?.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture) ?? "—";
    [Ignore]
    public string TiempoVisual => $"{MinutosTrabajados / 60:D2}:{MinutosTrabajados % 60:D2}";
    [Ignore]
    public string TardeVisual => MinutosTarde == 0 ? "—" : $"{MinutosTarde} min";
    [Ignore]
    public string ExtraVisual => MinutosExtra == 0 ? "—" : $"{MinutosExtra} min";
}
