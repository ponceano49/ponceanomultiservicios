using SQLite;

namespace PonceanoFacturador.Models;

public class HorarioEmpleado
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed("IX_HorarioEmpleado_Usuario_Empleado_Dia", 1, Unique = true)]
    public string UsuarioId { get; set; } = string.Empty;
    [Indexed("IX_HorarioEmpleado_Usuario_Empleado_Dia", 2, Unique = true)]
    public Guid EmpleadoId { get; set; }
    [Indexed("IX_HorarioEmpleado_Usuario_Empleado_Dia", 3, Unique = true)]
    public int DiaSemana { get; set; }
    public string HoraEntrada { get; set; } = "08:00";
    public string HoraSalida { get; set; } = "17:00";
    public int MinutosDescanso { get; set; } = 60;
}
