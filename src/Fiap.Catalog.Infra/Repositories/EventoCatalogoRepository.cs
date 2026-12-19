using Fiap.Catalog.Domain.Entity;
using Fiap.Catalog.Domain.Repositories;
using Fiap.Catalog.Infra.NoSql;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Fiap.Catalog.Infra.Repositories
{
  public class EventoCatalogoRepository : IEventoCatalogoRepository
  {
    private readonly MongoContext _context;
    private readonly ILogger<EventoCatalogoRepository> _logger;

    public EventoCatalogoRepository(MongoContext context, ILogger<EventoCatalogoRepository> logger)
    {
      _context = context;
      _logger = logger;
    }

    public void Registrar(EventoCatalogo evento)
    {
      // Dispara sem esperar (fire-and-forget): o log não pode deixar a operação mais lenta.
      _ = GravarAsync(evento);
    }

    private async Task GravarAsync(EventoCatalogo evento)
    {
      try
      {
        await _context.GarantirIndicesAsync();
        await _context.EventosCatalogo.InsertOneAsync(evento);
      }
      catch (Exception ex)
      {
        _logger.LogError(ex, "Falha ao gravar o evento {Tipo} no MongoDB.", evento.Tipo);
      }
    }

    public async Task<IReadOnlyList<EventoCatalogo>> BuscarAsync(
      FiltroEventoCatalogo filtro, int offSet, int limit, CancellationToken cancellationToken = default)
    {
      var builder = Builders<EventoCatalogo>.Filter;
      var filtros = new List<FilterDefinition<EventoCatalogo>>();

      if (!string.IsNullOrWhiteSpace(filtro.Tipo))
        filtros.Add(builder.Eq(x => x.Tipo, filtro.Tipo));

      if (filtro.JogoId.HasValue)
        filtros.Add(builder.Eq(x => x.JogoId, filtro.JogoId));

      if (filtro.UsuarioId.HasValue)
        filtros.Add(builder.Eq(x => x.UsuarioId, filtro.UsuarioId));

      if (filtro.De.HasValue)
        filtros.Add(builder.Gte(x => x.DataHora, ParaUtc(filtro.De.Value)));

      if (filtro.Ate.HasValue)
        filtros.Add(builder.Lte(x => x.DataHora, ParaUtc(filtro.Ate.Value)));

      var filtroFinal = filtros.Count == 0 ? builder.Empty : builder.And(filtros);

      return await _context.EventosCatalogo
        .Find(filtroFinal)
        .SortByDescending(x => x.DataHora)
        .Skip(offSet)
        .Limit(limit)
        .ToListAsync(cancellationToken);
    }

    private static DateTime ParaUtc(DateTime data) =>
      data.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(data, DateTimeKind.Utc)
        : data.ToUniversalTime();
  }
}
