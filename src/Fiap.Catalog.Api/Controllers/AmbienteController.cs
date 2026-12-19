using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fiap.Catalog.Api.Controllers
{
  [ApiController]
  [Route("api/[controller]")]
  [Authorize(Roles = "Administrador,Usuario")]
  public class AmbienteController : ControllerBase
  {
    readonly IConfiguration _configuration;

    public AmbienteController(IConfiguration configuration)
    {
      _configuration = configuration;
    }

    /// <summary>
    /// Verificar se as variáveis de ambiente (Azure Storage, MongoDB e JWT) estão sendo carregadas corretamente.
    /// Nenhum segredo é devolvido: só indicadores e nomes.
    /// </summary>
    /// <returns></returns>
    /// <response code="200"></response>
    [HttpGet("Variavel-Secret-V2")]
    [ProducesResponseType(typeof(string), 200)]
    [AllowAnonymous]
    public IActionResult Variavel()
    {
      var azureConnectionString = _configuration["AzureStorage:ConnectionString"];

      var variaveis = new
      {
        azureStorageConfigurado = !string.IsNullOrWhiteSpace(azureConnectionString),
        azureStorageConta = ObterNomeConta(azureConnectionString),
        mongoDbConfigurado = !string.IsNullOrWhiteSpace(_configuration["MongoDb:ConnectionString"]),
        mongoDbBanco = _configuration["MongoDb:Database"],
        redisConfigurado = !string.IsNullOrWhiteSpace(_configuration["Redis:ConnectionString"]),
        jwtKeyConfigurada = !string.IsNullOrWhiteSpace(_configuration["Jwt:Key"]),
        jwtIssuer = _configuration["Jwt:Issuer"],
        sqliteUrl = Environment.GetEnvironmentVariable("SQLITE_URL"),
        ambiente = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
      };

      return Ok(variaveis);
    }

    private static string? ObterNomeConta(string? connectionString)
    {
      return connectionString?
        .Split(';', StringSplitOptions.RemoveEmptyEntries)
        .FirstOrDefault(p => p.StartsWith("AccountName=", StringComparison.OrdinalIgnoreCase))?
        .Substring("AccountName=".Length);
    }
  }
}
