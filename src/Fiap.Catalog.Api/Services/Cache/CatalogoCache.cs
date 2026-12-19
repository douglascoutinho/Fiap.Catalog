using Microsoft.Extensions.Caching.Distributed;
using System.Globalization;
using System.Text.Json;

namespace Fiap.Catalog.Api.Services.Cache
{
  /// <summary>
  /// Cache das consultas do catálogo
  /// </summary>
  public class CatalogoCache
  {
    const string ChaveVersao = "catalogo:jogos:versao";

    readonly IDistributedCache _cache;
    readonly ILogger<CatalogoCache> _logger;
    readonly DistributedCacheEntryOptions _opcoes;

    public CatalogoCache(IDistributedCache cache, IConfiguration configuration, ILogger<CatalogoCache> logger)
    {
      _cache = cache;
      _logger = logger;

      var segundos = int.TryParse(configuration["Redis:TtlSegundos"], out var s) && s > 0 ? s : 60;
      _opcoes = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(segundos) };
    }

    /// <summary>
    /// Devolve o valor do cache ou, se não existir, executa a consulta e guarda o resultado.
    /// A chave inclui a "versão" dos jogos, então invalidar é só trocar a versão.
    /// </summary>
    public async Task<T> ObterOuCriarAsync<T>(string chave, Func<T> consulta)
    {
      string? chaveCompleta = null;

      try
      {
        chaveCompleta = $"catalogo:jogos:{await ObterVersaoAsync()}:{chave}";

        var json = await _cache.GetStringAsync(chaveCompleta);
        if (json != null)
        {
          var valor = JsonSerializer.Deserialize<T>(json);
          if (valor != null) return valor;
        }
      }
      catch (Exception ex)
      {
        _logger.LogWarning(ex, "Cache indisponível na leitura; consultando o banco.");
        chaveCompleta = null;
      }

      // Se a consulta falhar (por exemplo, jogo inexistente), a exceção sobe e nada é gravado.
      var resultado = consulta();

      if (chaveCompleta != null)
      {
        try
        {
          await _cache.SetStringAsync(chaveCompleta, JsonSerializer.Serialize(resultado), _opcoes);
        }
        catch (Exception ex)
        {
          _logger.LogWarning(ex, "Cache indisponível na gravação.");
        }
      }

      return resultado;
    }

    /// <summary>
    /// Invalida todas as consultas de jogos (lista e por id). Chamado após cadastrar ou alterar um jogo.
    /// </summary>
    public async Task InvalidarJogosAsync()
    {
      try
      {
        await _cache.SetStringAsync(ChaveVersao, DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture),
          new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1) });
      }
      catch (Exception ex)
      {
        _logger.LogWarning(ex, "Não foi possível invalidar o cache; ele expira sozinho pelo TTL.");
      }
    }

    async Task<string> ObterVersaoAsync() => await _cache.GetStringAsync(ChaveVersao) ?? "0";
  }
}
