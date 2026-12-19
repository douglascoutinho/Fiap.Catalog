namespace Fiap.Catalog.Api.Models.Evento
{
  public class GetEventosResponseDto
  {
    /// <summary>
    /// Identificador do evento
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Tipo do evento: JogoCriado, JogoAlterado, PedidoRealizado, PagamentoAprovado ou PagamentoReprovado
    /// </summary>
    public string Tipo { get; set; } = string.Empty;

    /// <summary>
    /// Identificador do jogo (quando aplicável)
    /// </summary>
    public int? JogoId { get; set; }

    /// <summary>
    /// Identificador do usuário (quando aplicável)
    /// </summary>
    public int? UsuarioId { get; set; }

    /// <summary>
    /// Data e hora do evento (UTC)
    /// </summary>
    public DateTime DataHora { get; set; }

    /// <summary>
    /// Detalhes do evento (quando aplicável)
    /// </summary>
    public Dictionary<string, string> Detalhes { get; set; } = new();
  }
}
