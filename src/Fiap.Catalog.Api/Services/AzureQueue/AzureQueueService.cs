using Azure.Storage.Queues;
using Fiap.Catalog.Domain.Services.Interface;
using System.Text.Json;

namespace Fiap.Catalog.Api.Services.AzureQueue
{
  /// <summary>
  /// Publica mensagens no Azure Storage Queue. Substitui o antigo PublishService (RabbitMQ).
  /// </summary>
  public class AzureQueueService : IQueueService
  {
    // Sem configuração, usa o emulador local (Azurite), assim como o RabbitMQ antigo caía em "localhost".
    private const string ConnectionStringPadrao = "UseDevelopmentStorage=true";

    private readonly IConfiguration _configuration;
    private readonly ILogger<AzureQueueService> _logger;
    private QueueServiceClient? _client;

    public AzureQueueService(IConfiguration configuration, ILogger<AzureQueueService> logger)
    {
      _configuration = configuration;
      _logger = logger;
    }

    /// <summary>
    /// Connection string da conta de armazenamento (ou do emulador, quando não configurada).
    /// </summary>
    public static string ObterConnectionString(IConfiguration configuration)
    {
      var connectionString = configuration["AzureStorage:ConnectionString"];

      return string.IsNullOrWhiteSpace(connectionString)
        ? ConnectionStringPadrao
        : connectionString.Trim();
    }

    /// <summary>
    /// Envia a mensagem (serializada em JSON, texto puro).
    /// O envio é "melhor esforço": como no PublishService original, uma falha no envio
    /// não desfaz a operação já gravada; ela é registrada em log.
    /// </summary>
    public async Task SendMessageAsync<T>(string targetQueue, T messageObject)
    {
      try
      {
        _client ??= new QueueServiceClient(ObterConnectionString(_configuration));

        var queue = _client.GetQueueClient(targetQueue);

        await queue.CreateIfNotExistsAsync();

        await queue.SendMessageAsync(JsonSerializer.Serialize(messageObject));
      }
      catch (Exception ex)
      {
        _logger.LogError(ex, "Falha ao enviar mensagem para a fila {Queue}.", targetQueue);
      }
    }
  }
}
