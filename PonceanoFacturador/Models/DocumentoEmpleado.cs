using SQLite;

namespace PonceanoFacturador.Models;

public class DocumentoEmpleado
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Indexed("IX_EmpleadoDocumento_Usuario_Empleado", 1)]
    public string UsuarioId { get; set; } = string.Empty;

    [Indexed("IX_EmpleadoDocumento_Usuario_Empleado", 2)]
    public Guid EmpleadoId { get; set; }

    public string NombreArchivo { get; set; } = string.Empty;
    public string RutaArchivo { get; set; } = string.Empty;
    public string TipoContenido { get; set; } = string.Empty;
    public string CategoriaDocumento { get; set; } = "Otros documentos";
    public long TamanoBytes { get; set; }
    public DateTime FechaCreacionUtc { get; set; }
}
