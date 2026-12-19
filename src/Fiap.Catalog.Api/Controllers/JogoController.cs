using Fiap.Catalog.Api.Models.Jogo;
using Fiap.Catalog.Api.Services.Cache;
using Fiap.Catalog.Domain.Entity;
using Fiap.Catalog.Domain.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fiap.Catalog.Api.Controllers
{
  [ApiController]
  [Route("api/[controller]")]
  [Authorize(Roles = "Administrador")]
  public class JogoController : ControllerBase
  {
    readonly JogoService _jogoService;
    readonly CatalogoCache _cache;

    public JogoController(JogoService jogoService, CatalogoCache cache)
    {
      _jogoService = jogoService;
      _cache = cache;
    }

    /// <summary>
    /// Retorna lista de Jogos
    /// </summary>
    /// <returns>Lista de Jogos</returns>
    /// <remarks></remarks>
    /// <response code="200">Lista de Todos as Jogos Encontrados</response>
    [HttpGet("")]
    [ProducesResponseType(typeof(GetJogosResponseDto[]), 200)]
    public async Task<IActionResult> Get(
      [FromQuery] bool? ativado,
      [FromQuery] int offSet = 0,
      [FromQuery] int limit = 50)
    {
      // Consulta cacheada no Redis (TTL curto; invalidada ao cadastrar ou alterar um jogo)
      var dto = await _cache.ObterOuCriarAsync($"lista:{ativado}:{offSet}:{limit}", () =>
      {
        IEnumerable<Jogo> dados = _jogoService.Buscar(ativado, offSet, limit);

        var chave = Guid.NewGuid();

        return dados.Select(x => new GetJogosResponseDto
        {
          Id = x.Id,
          Nome = x.Nome,
          Preco = x.Preco,
          Chave = chave,
          Ativo = x.Ativo,
          DataCadastro = x.DataCadastro
        }).ToArray();
      });

      return Ok(dto);
    }

    /// <summary>
    /// Retorna Um Jogo
    /// </summary>
    /// <returns>Jogos</returns>
    /// <remarks></remarks>
    /// <response code="200">Jogo Encontrado</response>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(GetJogoResponseDto), 200)]
    public async Task<IActionResult> GetById([FromRoute] int id)
    {
      var dto = await _cache.ObterOuCriarAsync($"id:{id}", () =>
      {
        var jogo = _jogoService.BuscarPorId(id);

        return new GetJogoResponseDto
        {
          Id = jogo.Id,
          Nome = jogo.Nome,
          Preco = jogo.Preco,
          Ativo = jogo.Ativo,
          DataCadastro = jogo.DataCadastro
        };
      });

      return Ok(dto);
    }


    /// <summary>
    /// Inclui um Jogo
    /// </summary>
    /// <param name="dto">Corpo da requisição</param>
    /// <returns></returns>
    /// <response code="200"></response>
    [HttpPost("")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> Post([FromBody] PostJogoRequestDto dto)
    {
      var jogo = new Jogo(dto.Nome, dto.Preco);  

      _jogoService.Incluir(jogo);

      await _cache.InvalidarJogosAsync();

      return Ok("Jogo Cadastrado Com Sucesso.");
    }

    /// <summary>
    /// Altera um Jogo
    /// </summary>
    /// <param name="id">Identificador do Jogo</param>
    /// <param name="put">Corpo com dados a serem modificados</param>
    /// <returns></returns>
    /// <response code="200"></response>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> Put([FromRoute] int id, PutJogoRequestDto put)
    {
      var jogoExistente = _jogoService.BuscarPorId(id);

      _jogoService.Alterar(
        jogoExistente,
        put.Nome,
        put.Preco,
        put.Ativo
      );
      
      await _cache.InvalidarJogosAsync();

      return Ok("Jogo Atualizado Com Sucesso.");
    }
  }
}