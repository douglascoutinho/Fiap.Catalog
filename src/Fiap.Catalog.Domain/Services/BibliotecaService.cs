using Fiap.Catalog.Domain.Entity;
using Fiap.Catalog.Domain.Entity.Enum;
using Fiap.Catalog.Domain.Repositories;
using Fiap.Catalog.Domain.Services.Event;
using Fiap.Catalog.Domain.Services.Interface;
using System.Data;
using System.Globalization;

namespace Fiap.Catalog.Domain.Services
{
  public class BibliotecaService
  {
    IJogoBibliotecaRepository _jogoBibliotecaRepository;
    IQueueService _queue;
    IEventoCatalogoRepository _eventos;

    public BibliotecaService(IJogoBibliotecaRepository jogoBibliotecaRepository, IQueueService queue, IEventoCatalogoRepository eventos)
    {
      _jogoBibliotecaRepository = jogoBibliotecaRepository;
      _queue = queue;
      _eventos = eventos;
    }

    public ICollection<JogoBiblioteca> Buscar(bool? ativo, int offSet, int limit)
    {
      var query = _jogoBibliotecaRepository.Get();

      if (ativo != null)
        query = query.Where(a => a.Ativo == ativo);

      query = query.Skip(offSet).Take(limit);

      return query.ToList();
    }

    public async Task RealizarPedido(JogoBiblioteca comprar, string email)
    {
      var result = new EventResult<ProcessarPagamentoEvent>
      {
        Key = Guid.NewGuid(),
        Event = "OrderPlacedEvent",

        Data = new ProcessarPagamentoEvent
        {
          IdUsuario = comprar.Id_Usuario,
          IdJogo = comprar.Id_Jogo,
          Email = email,
          Preco = comprar.Preco
        }
      };

      // Envia mensagem para a fila do Azure (Api - Pagamento) solicitando a aprovação do pagamento
      await _queue.SendMessageAsync("queue-order-placed", result);

      _eventos.Registrar(new EventoCatalogo
      (
        tipo: TipoEventoCatalogoEnum.PedidoRealizado.ToString(),
        jogoId: comprar.Id_Jogo,
        usuarioId: comprar.Id_Usuario,
        detalhes: new Dictionary<string, string>
        {
          ["preco"] = comprar.Preco.ToString(CultureInfo.InvariantCulture),
          ["chave"] = result.Key.ToString()
        }
      ));
    }

    public async Task Incluir(EventResult<ProcessarPagamentoEvent>? eventResult)
    {
      // Mensagem vazia ou sem dados: não há o que incluir na biblioteca.
      if (eventResult?.Data is null) return;

      if (eventResult.Data.StatusPagamento == Entity.Enum.StatusPagamentoEnum.Reprovado)
      {
        _eventos.Registrar(new EventoCatalogo
        (
          tipo: TipoEventoCatalogoEnum.PagamentoReprovado.ToString(),
          jogoId: eventResult.Data.IdJogo,
          usuarioId: eventResult.Data.IdUsuario,
          detalhes: new Dictionary<string, string> { ["chave"] = eventResult.Key.ToString() }
        ));

        return;
      }

      var adicinarBiblioteca = new JogoBiblioteca
      (
        idUsuario: eventResult.Data.IdUsuario,
        idJogo: eventResult.Data.IdJogo,
        preco: eventResult.Data.Preco
      );

      _jogoBibliotecaRepository.Add(adicinarBiblioteca);

      _jogoBibliotecaRepository.Commit();

      _eventos.Registrar(new EventoCatalogo
      (
        tipo: TipoEventoCatalogoEnum.PagamentoAprovado.ToString(),
        jogoId: eventResult.Data.IdJogo,
        usuarioId: eventResult.Data.IdUsuario,
        detalhes: new Dictionary<string, string>
        {
          ["preco"] = eventResult.Data.Preco.ToString(CultureInfo.InvariantCulture),
          ["chave"] = eventResult.Key.ToString()
        }
      ));
    }
  }
}
