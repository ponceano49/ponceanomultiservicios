using System.Globalization;
using SQLite;

namespace PonceanoFacturador.Models;

public class Empleado
{
    public const string CategoriaGeneral = "General";
    public const string CategoriaZonaFranca = "Zona franca";
    public const string CategoriaServicioDomestico = "Servicio doméstico";
    public const string CategoriaMenorEdad = "Menor de edad";

    [PrimaryKey]
    public Guid Id { get; set; }

    [Indexed("IX_Empleado_Usuario_Cedula", 1, Unique = true)]
    public string UsuarioId { get; set; } = string.Empty;

    public string NombreCompleto { get; set; } = string.Empty;

    [Indexed("IX_Empleado_Usuario_Cedula", 2, Unique = true)]
    public string Cedula { get; set; } = string.Empty;

    public string Direccion { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public DateTime? FechaNacimiento { get; set; }
    public string EstadoCivil { get; set; } = "Soltero";
    public string GrupoSanguineo { get; set; } = string.Empty;
    public int PersonasCargo { get; set; }
    public string NombreContactoEmergencia { get; set; } = string.Empty;
    public string ParentescoEmergencia { get; set; } = string.Empty;
    public string TelefonoEmergencia { get; set; } = string.Empty;
    public DateTime FechaIngreso { get; set; }
    public DateTime? FechaSalida { get; set; }
    public string Cargo { get; set; } = string.Empty;
    public string Departamento { get; set; } = string.Empty;

    [Ignore]
    public decimal SueldoBase { get; set; }

    [Column("SueldoBase")]
    public string SueldoBaseAlmacenado
    {
        get => SueldoBase.ToString("F2", CultureInfo.InvariantCulture);
        set => SueldoBase = decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var monto) ? monto : 0m;
    }

    public string TipoContrato { get; set; } = "Indefinido";
    public string RegimenPago { get; set; } = "Mensual";
    public string BancoNombre { get; set; } = string.Empty;
    public string NumeroCuentaBancaria { get; set; } = string.Empty;
    public string Ars { get; set; } = string.Empty;
    public string Afp { get; set; } = string.Empty;
    public string AfpNumeroAfiliacion { get; set; } = string.Empty;
    public string SfsNombre { get; set; } = string.Empty;
    public string SfsNumeroAfiliacion { get; set; } = string.Empty;
    public string NumeroSeguridadSocial { get; set; } = string.Empty;
    public string Observaciones { get; set; } = string.Empty;
    public bool SujetoRetencionIsr { get; set; } = true;
    public string CategoriaSalarioMinimo { get; set; } = CategoriaGeneral;
    public string Estado { get; set; } = "Activo";
    public DateTime FechaCreacionUtc { get; set; }
    public DateTime FechaActualizacionUtc { get; set; }
}
