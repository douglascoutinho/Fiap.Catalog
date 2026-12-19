using Fiap.Catalog.Domain.Entity;

namespace Fiap.Catalog.Domain.Repositories
{
  public interface IEventoCatalogoRepository
  {
    void Registrar(EventoCatalogo evento);
    Task<IReadOnlyList<EventoCatalogo>> BuscarAsync(FiltroEventoCatalogo filtro, int offSet, int limit, CancellationToken cancellationToken = default);
  }
}
