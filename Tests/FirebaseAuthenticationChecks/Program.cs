using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PonceanoLicenciaAPI;

var services = new ServiceCollection();
services.AddLogging();
services.AddFirebaseIdTokenAuthentication(new ConfigurationBuilder().AddInMemoryCollection(
    new Dictionary<string, string?> { ["Firebase:ProjectId"] = "test-firebase-project" }).Build());
using var provider = services.BuildServiceProvider();
var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("local-test-key-only-at-least-32-bytes"));
var validation = options.TokenValidationParameters.Clone();
validation.IssuerSigningKey = key;
validation.ValidateIssuerSigningKey = true;
var issuer = "https://securetoken.google.com/test-firebase-project";

await CheckToken("uid-prueba", "Cliente@Example.test", true, true);
await CheckToken("uid-prueba", "cliente@example.test", false, false);
await CheckToken("", "cliente@example.test", true, false);
await CheckToken("uid-prueba", "correo-invalido", true, false);
await CheckInvalidToken("https://securetoken.google.com/otro-proyecto", "test-firebase-project", DateTime.UtcNow.AddMinutes(5), key);
await CheckInvalidToken(issuer, "otro-proyecto", DateTime.UtcNow.AddMinutes(5), key);
await CheckInvalidToken(issuer, "test-firebase-project", DateTime.UtcNow.AddMinutes(-10), key);
await CheckInvalidToken(issuer, "test-firebase-project", DateTime.UtcNow.AddMinutes(5),
    new SymmetricSecurityKey(Encoding.UTF8.GetBytes("other-local-test-key-at-least-32-bytes")));
Console.WriteLine("FirebaseAuthenticationChecks: pruebas superadas.");

async Task CheckToken(string subject, string email, bool verified, bool expected)
{
    var token = new JwtSecurityToken(issuer, "test-firebase-project", new[]
    {
        new Claim("sub", subject), new Claim("email", email),
        new Claim("email_verified", verified ? "true" : "false", ClaimValueTypes.Boolean)
    }, expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
    var encoded = new JwtSecurityTokenHandler().WriteToken(token);
    var result = await options.TokenHandlers[0].ValidateTokenAsync(encoded, validation);
    if (!result.IsValid) throw new Exception("La firma de prueba no fue validada.", result.Exception);
    var principal = new ClaimsPrincipal(result.ClaimsIdentity);
    var context = new TokenValidatedContext(new DefaultHttpContext(),
        new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler)), options)
    { Principal = principal };
    await options.Events.TokenValidated(context);
    var accepted = context.Result?.Failure is null;
    if (accepted != expected) throw new Exception($"Resultado Firebase inesperado para verified={verified} subject vacío={subject.Length == 0}.");
    if (expected && (principal.FindFirst("sub")?.Value != subject ||
        !FirebaseAuthentication.TryGetVerifiedEmail(principal, out var normalized) || normalized != email.ToLowerInvariant()))
        throw new Exception("Los claims Firebase no se conservaron o el correo no se normalizó.");
}

async Task CheckInvalidToken(string tokenIssuer, string audience, DateTime expiration, SecurityKey signingKey)
{
    var token = new JwtSecurityToken(tokenIssuer, audience, new[] { new Claim("sub", "uid-prueba") },
        expires: expiration, signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
    var result = await options.TokenHandlers[0].ValidateTokenAsync(new JwtSecurityTokenHandler().WriteToken(token), validation);
    if (result.IsValid) throw new Exception("Un token con emisor, audiencia, vencimiento o firma inválidos fue aceptado.");
}
