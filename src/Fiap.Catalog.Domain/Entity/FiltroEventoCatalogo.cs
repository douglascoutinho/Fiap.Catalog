namespace Fiap.Catalog.Domain.Entity
{
  public class FiltroEventoCatalogo
  {
    protected FiltroEventoCatalogo() { }

    public FiltroEventoCatalogo(string? tipo, int? jogoId, int? usuarioId, DateTime? dataInicio, DateTime? dataFim)
    {
      Tipo = tipo;
      JogoId = jogoId;
      UsuarioId = usuarioId;
      De = dataInicio;
      Ate = dataFim;
    }

    public string? Tipo { get; private set; }
    public int? JogoId { get; private set; }
    public int? UsuarioId { get; private set; }
    public DateTime? De { get; private set; }
    public DateTime? Ate { get; private set; }
  }
}
