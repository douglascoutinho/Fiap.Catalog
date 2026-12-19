using Fiap.Catalog.Api.Services.AzureQueue;
using Fiap.Catalog.Api.Services.Cache;
using StackExchange.Redis;
using Fiap.Catalog.Domain.Repositories;
using Fiap.Catalog.Domain.Services.Interface;
using Fiap.Catalog.Infra.NoSql;
using Fiap.Catalog.Infra.Repositories;

namespace Fiap.Catalog.Api.Services.IoC
{
	/// <summary>
	/// Classe de configuração de IoC
	/// </summary>
	public static class Configuration
	{
		/// <summary>
		/// Registrar as dependencias dentro do motor de IoC
		/// </summary>
		/// <param name="services"></param>
		/// <param name="configuration"></param>
		/// <returns></returns>
		public static IServiceCollection RegisterDependencies(this IServiceCollection services, IConfiguration configuration)
		{
      // Consumidor da fila de pagamento processado (Azure Storage Queue)
      services.AddHostedService<ConsumerPaymentProcessedEventService>();

      //Interfaces
      services.AddSingleton<IQueueService, AzureQueueService>();

      // Repositórios
      services.AddScoped<IJogoRepository, JogoRepository>();
      services.AddScoped<IJogoBibliotecaRepository, JogoBibliotecaRepository>();

      // NoSQL (MongoDB): eventos/auditoria do catálogo
      var mongoPadrao = new MongoSettings();
      var mongoSettings = new MongoSettings
      {
        ConnectionString = ValorOuPadrao(configuration["MongoDb:ConnectionString"], mongoPadrao.ConnectionString),
        Database = ValorOuPadrao(configuration["MongoDb:Database"], mongoPadrao.Database),
        EventosCollection = ValorOuPadrao(configuration["MongoDb:EventosCollection"], mongoPadrao.EventosCollection)
      };

      services.AddSingleton(mongoSettings);
      services.AddSingleton<MongoContext>();
      services.AddScoped<IEventoCatalogoRepository, EventoCatalogoRepository>();

   
      services.AddSingleton<CatalogoCache>();

      // Domain Services			
      services.AddScoped<Domain.Services.JogoService>();
      services.AddScoped<Domain.Services.BibliotecaService>();
      services.AddScoped<Domain.Services.EventoCatalogoService>();

      return services;
		}

		private static string ValorOuPadrao(string? valor, string padrao) =>
			string.IsNullOrWhiteSpace(valor) ? padrao : valor.Trim();
	}
}
