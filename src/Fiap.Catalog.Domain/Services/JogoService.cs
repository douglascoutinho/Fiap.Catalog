using Fiap.Catalog.Domain.Entity;
using Fiap.Catalog.Domain.Entity.Enum;
using Fiap.Catalog.Domain.Repositories;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;

namespace Fiap.Catalog.Domain.Services
{
  public class JogoService
  {
    IJogoRepository _jogoRepository;
    IEventoCatalogoRepository  _eventoCatalogoRepository;

    public JogoService(IJogoRepository jogoRepository, IEventoCatalogoRepository  eventoCatalogoRepository)
    {
      _jogoRepository = jogoRepository;
      _eventoCatalogoRepository = eventoCatalogoRepository;
    }

    public ICollection<Jogo> Buscar(bool? ativo, int offSet, int limit)
    {
      var query = _jogoRepository.Get();

      if (ativo != null)
        query = query.Where(a => a.Ativo == ativo);

      query = query.Skip(offSet).Take(limit);

      return query.ToList();
    }

    public Jogo BuscarPorId(int id)
    {
      var Jogo = _jogoRepository.GetById(id);

      if (Jogo == null)
        throw new ValidationException("Informado identificador que não existe.");

      return Jogo;
    }

    public void Incluir(Jogo jogo)
    {
      var JogoExistente = _jogoRepository.GetById(jogo.Id);

      if (JogoExistente != null)
        throw new ApplicationException("Informado identificador já existe.");

      _jogoRepository.Add(jogo);

      _jogoRepository.Commit();

      _eventoCatalogoRepository.Registrar(new EventoCatalogo
      (
        tipo: TipoEventoCatalogoEnum.JogoCriado.ToString(),
        jogoId: jogo.Id,
        detalhes: new Dictionary<string, string>
        {
          ["nome"] = jogo.Nome ?? string.Empty,
          ["preco"] = jogo.Preco.ToString(CultureInfo.InvariantCulture)
        }
      ));
    }

    public void Alterar(Jogo jogoExistente, string? nome, decimal preco, bool ativo)
    {

      if (jogoExistente == null)
        throw new ValidationException("Informado identificador que não existe.");

      jogoExistente.Atualizar
      (
          nome,
          preco,
          ativo
      );

      _jogoRepository.Update(jogoExistente);

      _jogoRepository.Commit();

      _eventoCatalogoRepository.Registrar(new EventoCatalogo
      (
        tipo: TipoEventoCatalogoEnum.JogoAlterado.ToString(),
        jogoId: jogoExistente.Id,
        detalhes: new Dictionary<string, string>
        {
          ["nome"] = nome ?? string.Empty,
          ["preco"] = preco.ToString(CultureInfo.InvariantCulture),
          ["ativo"] = ativo.ToString()
        }
      ));
    }
  }
}
