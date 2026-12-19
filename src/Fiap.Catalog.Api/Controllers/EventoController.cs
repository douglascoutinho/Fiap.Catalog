using Fiap.Catalog.Api.Models.Evento;
using Fiap.Catalog.Domain.Entity;
using Fiap.Catalog.Domain.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fiap.Catalog.Api.Controllers
{
  [ApiController]
  [Route("api/[controller]")]
  [Authorize(Roles = "Administrador")]
  public class EventoController : ControllerBase
  {
    readonly EventoCatalogoService _eventoCatalogoService;

    public EventoController(EventoCatalogoService eventoCatalogoService)
    {
      _eventoCatalogoService = eventoCatalogoService;
    }

    /// <summary>
    /// Consulta os eventos do catálogo gravados no MongoDB (jogo criado/alterado, compra, pedido e pagamento).
    /// </summary>
    /// <param name="tipo">JogoCriado, JogoAlterado, PedidoRealizado, PagamentoAprovado ou PagamentoReprovado</param>
    /// <param name="idJogo">Identificador do jogo</param>
    /// <param name="idUsuario">Identificador do usuário</param>
    /// <param name="de">Data inicial (UTC)</param>
    /// <param name="ate">Data final (UTC)</param>
    /// <param name="offSet">Quantidade de registros a pular</param>
    /// <param name="limit">Quantidade máxima de registros (1 a 200)</param>
    /// <response code="200">Eventos encontrados, do mais recente para o mais antigo</response>
    [HttpGet("")]
    [ProducesResponseType(typeof(GetEventosResponseDto[]), 200)]
    public async Task<IActionResult> Get(
      [FromQuery] string? tipo,
      [FromQuery] int? idJogo,
      [FromQuery] int? idUsuario,
      [FromQuery] DateTime? de,
      [FromQuery] DateTime? ate,
      [FromQuery] int offSet = 0,
      [FromQuery] int limit = 50,
      CancellationToken cancellationToken = default)
    {
      var filtro = new FiltroEventoCatalogo
      (
        tipo: tipo,
        jogoId: idJogo,
        usuarioId: idUsuario,
        dataInicio: de,
        dataFim: ate
      );

      var eventos = await _eventoCatalogoService.BuscarAsync(filtro, Math.Max(offSet, 0), Math.Clamp(limit, 1, 200), cancellationToken);

      var dto = eventos.Select(x => new GetEventosResponseDto
      {
        Id = x.Id,
        Tipo = x.Tipo,
        JogoId = x.JogoId,
        UsuarioId = x.UsuarioId,
        DataHora = x.DataHora,
        Detalhes = x.Detalhes
      }).ToArray();

      return Ok(dto);
    }
  }
}
