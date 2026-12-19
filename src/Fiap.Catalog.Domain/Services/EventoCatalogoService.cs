using Fiap.Catalog.Domain.Entity;
using Fiap.Catalog.Domain.Repositories;

namespace Fiap.Catalog.Domain.Services
{
  public class EventoCatalogoService
  {
    IEventoCatalogoRepository _eventoCatalogoRepository;

    public EventoCatalogoService(IEventoCatalogoRepository eventoCatalogoRepository)
    {
      _eventoCatalogoRepository = eventoCatalogoRepository;
    }

    public Task<IReadOnlyList<EventoCatalogo>> BuscarAsync(FiltroEventoCatalogo filtro, int offSet, int limit, CancellationToken cancellationToken = default)
    {
      return _eventoCatalogoRepository.BuscarAsync(filtro, offSet, limit, cancellationToken);
    }
  }
}
