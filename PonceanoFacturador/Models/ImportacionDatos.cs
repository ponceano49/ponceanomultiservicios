using SQLite;

namespace PonceanoFacturador.Models;

[Table("ImportacionDatosHistorial")]
public sealed class ImportacionDatosHistorial
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed("IX_ImportacionDatos_Usuario_Fecha", 1)]
    public string UsuarioId { get; set; } = string.Empty;
    [Indexed("IX_ImportacionDatos_Usuario_Fecha", 2)]
    public DateTime FechaUtc { get; set; }
    public string TipoDatos { get; set; } = string.Empty;
    public string NombreArchivo { get; set; } = string.Empty;
    public int RegistrosValidos { get; set; }
    public int RegistrosConError { get; set; }
    public int RegistrosDuplicados { get; set; }
    public int RegistrosImportados { get; set; }
}
