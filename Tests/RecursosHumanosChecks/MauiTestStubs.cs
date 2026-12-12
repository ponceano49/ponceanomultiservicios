global using Microsoft.Maui.Storage;

namespace Microsoft.Maui.Storage
{
    public static class FileSystem
    {
        public static string AppDataDirectory => Path.GetTempPath();
    }
}

namespace PonceanoFacturador.Models
{
    public readonly record struct Color(string Value)
    {
        public static Color FromArgb(string value) => new(value);
    }
}

namespace PonceanoFacturador.Services
{
    public static class LicenciaPruebaService
    {
        public const int DuracionPruebaDias = 30;
        public const string TipoPrueba = "Prueba gratuita";
    }

    public static class FormatoEnvioDgiiService
    {
        public static IReadOnlyList<string> ValidarRegistro(PonceanoFacturador.Models.RegistroFiscal registro, string tipo, DateTime inicio) => [];
    }

    public sealed record ProblemaRegistroFiscal(PonceanoFacturador.Models.RegistroFiscal Registro, IReadOnlyList<string> Errores);
}
