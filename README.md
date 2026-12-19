# Fiap.Catalog

API de **catálogo de jogos** da plataforma Fiap Cloud Games. Ela cuida do cadastro de jogos, da biblioteca de jogos de cada usuário e do início do fluxo de compra, e registra o histórico das operações.

| O que faz | Como |
|---|---|
| Cadastro de jogos e biblioteca dos usuários | **SQLite** (EF Core). O banco já vem no repositório |
| Autenticação e autorização | Valida o token **JWT** gerado pela API de usuários (`Fiap.Users`), com perfis `Administrador` e `Usuario` |
| Cache das consultas de jogos | **Redis** (`IDistributedCache` + StackExchange.Redis), com TTL de 60 s |
| Histórico de eventos (jogo criado/alterado, compra, pedido, pagamento) | **MongoDB** (NoSQL), com o driver oficial `MongoDB.Driver` |
| Pedido de compra | Publica na fila `queue-order-placed` do **Azure Storage Queue**, para a API de pagamentos |
| Pagamento processado | Consome a fila `catalogo-payment-processed-event` e coloca o jogo na biblioteca do usuário |

## Sumário

1. [Arquitetura](#arquitetura)
2. [Estrutura do projeto](#estrutura-do-projeto)
3. [Pré-requisitos](#pré-requisitos)
4. [Início rápido (Docker Compose)](#início-rápido-docker-compose)
5. [Executando sem container (dotnet run)](#executando-sem-container-dotnet-run)
6. [Usando a API](#usando-a-api)
7. [Configuração](#configuração)
8. [Fluxo de compra e filas do Azure](#fluxo-de-compra-e-filas-do-azure)
9. [Eventos no MongoDB](#eventos-no-mongodb)
10. [Cache com Redis](#cache-com-redis)
11. [Docker: build e publicação da imagem](#docker-build-e-publicação-da-imagem)
12. [Executando no Kubernetes](#executando-no-kubernetes)
13. [API Gateway (Kong), opcional](#api-gateway-kong-opcional)
14. [Problemas comuns](#problemas-comuns)
15. [Pontos de atenção](#pontos-de-atenção)

## Arquitetura

```
                      ┌────────────────────────────┐
  Cliente / Swagger ─▶│       Fiap.Catalog.Api     │◀── token JWT (gerado pela API de usuários)
                      │  (ASP.NET Core 8, JWT)     │
                      └──┬──────────┬───────────┬──┘
                         │          │           │
                         ▼          ▼           ▼
                     SQLite      MongoDB     Azure Storage Queue        Redis
                   (jogos e     (eventos)    ├─ queue-order-placed      (cache de
                                                                         consultas) ──────────▶ API de pagamentos
                   biblioteca)                └─ catalogo-payment-processed-event ◀── API de pagamentos
```

- Se o **Redis**, o **MongoDB** ou a **fila** estiverem fora do ar, o cadastro e a consulta continuam funcionando. A falha é registrada no log (envio "melhor esforço").
- A gravação do evento no MongoDB não deixa a requisição mais lenta.
- A API de catálogo **não gera tokens**: o login é feito na API de usuários.

## Estrutura do projeto

```
.
├── README.md
├── k8s/                          # Manifestos Kubernetes (aplicar em ordem numérica)
│   ├── 01-secret-catalog-database.yaml
│   ├── 02-secret-catalog-key.yaml
│   ├── 03-deployment-catalog.yaml
│   ├── 04-svc-catalog-api.yaml
│   ├── 05-mongodb.yaml
│   └── 06-redis.yaml
└── src/
    ├── docker-compose.yml        # Ambiente local: Azurite + MongoDB + API
    ├── Fiap.Catalog.sln
    ├── Fiap.Catalog.Api/         # Controllers, Swagger, JWT, fila do Azure, Dockerfile
    ├── Fiap.Catalog.Domain/      # Entidades, regras e serviços de domínio
    └── Fiap.Catalog.Infra/       # EF Core (SQLite), MongoDB e catalog_data_base.db
```

## Pré-requisitos

| Para | Você precisa de |
|---|---|
| Qualquer caminho | [Git](https://git-scm.com/downloads) |
| Docker Compose (recomendado) | [Docker Desktop](https://www.docker.com/products/docker-desktop/) |
| Rodar sem container | [.NET SDK 8.0](https://dotnet.microsoft.com/download) e Docker (apenas para o MongoDB e o Azurite) |
| Kubernetes | [kubectl](https://kubernetes.io/docs/tasks/tools/) e um cluster local (Docker Desktop com Kubernetes ligado, kind ou minikube) |
| Obter o token | A API de usuários (`Fiap.Users`) rodando, em qualquer ambiente |
| Fila no Azure real (opcional) | Uma conta de armazenamento do Azure. Sem ela, o projeto usa o emulador local (Azurite) |

## Início rápido (Docker Compose)

Sobe a API, o MongoDB, o Redis e o emulador da fila (Azurite) com poucos comandos.

**1. Clone o repositório**

```bash
git clone https://github.com/douglascoutinho/<nome-do-repositorio>.git
cd <nome-do-repositorio>/src
```

**2. Suba o ambiente**

```bash
docker compose up --build -d
```

A primeira vez demora, porque baixa as imagens e compila a API.

**3. Confira se está tudo no ar**

```bash
docker compose ps
docker compose logs -f api-catalog
```

Os quatro serviços (`azurite`, `mongo`, `redis`, `api-catalog`) devem estar `running`.

**4. Abra o Swagger**

http://localhost:8082/swagger/index.html

**5. Obtenha um token na API de usuários e use aqui**

Veja [Usando a API](#usando-a-api).

| Serviço | Endereço |
|---|---|
| Swagger da API | http://localhost:8082/swagger/index.html |
| MongoDB | `mongodb://localhost:27018` |
| Redis | `localhost:6380` |
| Azurite (fila) | `http://127.0.0.1:10002/devstoreaccount1` |

> As portas do MongoDB (**27018**), do Azurite (**10002**) e do Redis (**6380**) são diferentes das usadas no compose da API de usuários (27017 e 10001; o Redis só existe no catálogo), e o compose tem nome próprio (`fiap-catalog`). Assim, as duas APIs rodam ao mesmo tempo na mesma máquina.

**Comandos úteis**

```bash
docker compose down        # para os containers (mantém os dados do Mongo e do Azurite)
docker compose down -v     # para e apaga os volumes (Mongo e Azurite)
docker compose up --build -d api-catalog   # recompila só a API depois de alterar o código
```

**Usando uma conta real do Azure em vez do emulador**

Defina a variável antes de subir (nunca coloque a string real em arquivo versionado):

```bash
# Linux / macOS
export AZURE_STORAGE_CONNECTION_STRING="<connection-string-da-conta>"
# Windows (PowerShell)
$env:AZURE_STORAGE_CONNECTION_STRING = "<connection-string-da-conta>"

docker compose up --build -d
```

**Trocando a chave do JWT**

O compose usa a chave de demonstração, a mesma da API de usuários. Para usar outra, defina `JWT_KEY` (mínimo de 16 caracteres) antes de subir, **igual à da API de usuários**:

```bash
export JWT_KEY="uma-chave-longa-e-aleatoria"      # PowerShell: $env:JWT_KEY = "..."
```

## Executando sem container (dotnet run)

Útil para depurar. A API roda na sua máquina e só o MongoDB e o Azurite usam Docker.

**1. Suba as dependências**

```bash
cd src
docker compose up -d mongo azurite redis
```

**2. Aponte a API para elas**

O `appsettings.Development.json` já traz a chave de demonstração do JWT, mas o Mongo, o Azurite e o Redis do compose usam portas diferentes das padrão. Guarde os valores nos *user secrets* (fora do repositório):

```bash
cd Fiap.Catalog.Api
dotnet user-secrets set "MongoDb:ConnectionString" "mongodb://localhost:27018"
dotnet user-secrets set "Redis:ConnectionString" "localhost:6380"
dotnet user-secrets set "AzureStorage:ConnectionString" "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;QueueEndpoint=http://127.0.0.1:10002/devstoreaccount1;"
```

A chave acima é a chave pública conhecida do Azurite, que só serve para o emulador. Se a API de usuários usar outra chave de JWT, defina a mesma aqui: `dotnet user-secrets set "Jwt:Key" "<a-mesma-chave>"`.

**3. Rode a API**

Execute **a partir da pasta `Fiap.Catalog.Api`**: é dela que a API acha o banco `../Fiap.Catalog.Infra/catalog_data_base.db`.

```bash
dotnet run --launch-profile http
```

Swagger: http://localhost:5229/swagger. No Visual Studio, abra `Fiap.Catalog.sln`, defina `Fiap.Catalog.Api` como projeto de inicialização e pressione F5.

> Sem o Redis configurado a API usa um cache em memória local. Sem o MongoDB ou o Azurite no ar ela continua funcionando, mas aparecem erros no log.

## Usando a API

### 1. Obter o token (na API de usuários)

O token é gerado pela API de usuários. Com ela rodando (por exemplo, em `http://localhost:8081`), faça o login em `POST /api/Auth`:

```bash
curl -X POST http://localhost:8081/api/Auth \
  -H "Content-Type: application/json" \
  -d '{"login":"<e-mail-do-usuario>","senha":"<senha>"}'
```

No PowerShell use `curl.exe` em vez de `curl`. A resposta traz o token (válido por 30 minutos):

```json
{ "token": "eyJhbGciOiJIUzI1NiIs..." }
```

Os usuários e as senhas de exemplo estão no README da API de usuários.

### 2. Usar o token no catálogo

No Swagger do catálogo, clique em **Authorize** e cole o token **com a palavra `Bearer` na frente**:

```
Bearer eyJhbGciOiJIUzI1NiIs...
```

Pelo terminal, envie o cabeçalho `Authorization: Bearer <token>`.

> O token só é aceito se a chave (`Jwt:Key`) e o emissor (`Jwt:Issuer`, `Fiap.Cloud.Games`) forem os mesmos nas duas APIs.

### 3. Endpoints

| Método e rota | Acesso | Descrição |
|---|---|---|
| `GET /api/Jogo` | Administrador | Lista jogos. Filtros: `ativado`, `offSet`, `limit`. **Cacheado no Redis** |
| `GET /api/Jogo/{id}` | Administrador | Busca um jogo. **Cacheado no Redis** |
| `POST /api/Jogo` | Administrador | Cadastra um jogo |
| `PUT /api/Jogo/{id}` | Administrador | Altera nome, preço e situação (`ativo`) |
| `POST /api/Jogo/Comprar` | Administrador | Compra direta: grava o jogo na biblioteca do usuário do token, **sem passar pelo pagamento** |
| `GET /api/Biblioteca` | Administrador e Usuario | Lista a biblioteca (jogos comprados). Filtros: `ativado`, `offSet`, `limit` |
| `POST /api/Biblioteca` | Administrador e Usuario | Faz um **pedido** de compra: publica na fila `queue-order-placed` e aguarda o pagamento |
| `GET /api/Evento` | Administrador | Consulta os eventos gravados no MongoDB |
| `GET /api/Ambiente/Variavel-Secret-V2` | Público | Diagnóstico das variáveis de ambiente (não devolve nenhum segredo) |

**Cadastrar um jogo** (`POST /api/Jogo`)

```json
{
  "nome": "Super Fiap Bros",
  "preco": 99.9
}
```

**Fazer um pedido** (`POST /api/Biblioteca`)

```json
{
  "id_Jogo": 1,
  "preco": 99.9,
  "email": "maria@exemplo.com"
}
```

O usuário do pedido vem do token (claim `identificador-usuario`). O jogo precisa existir no catálogo.

Erros de validação voltam como `400` no formato `{"StatusCode":400,"Errors":["..."]}`. Token ausente ou inválido volta como `401`, e perfil sem permissão como `403`.

## Configuração

Em variáveis de ambiente, o `:` do `appsettings` vira `__` (por exemplo, `MongoDb:ConnectionString` vira `MongoDb__ConnectionString`).

| Variável | Descrição | Padrão |
|---|---|---|
| `ASPNETCORE_URLS` | Endereço de escuta da API | `http://+:8082` (container) |
| `ASPNETCORE_ENVIRONMENT` | Ambiente da aplicação | `Development` |
| `Jwt__Key` | Chave de assinatura dos tokens (mínimo de 16 caracteres). **Igual à da API de usuários** | chave de demonstração |
| `Jwt__Issuer` | Emissor do token | `Fiap.Cloud.Games` |
| `SQLITE_URL` | String de conexão do SQLite. Vazia, a API usa o `.db` da pasta `Fiap.Catalog.Infra` | `Data Source=/app/database/catalog_data_base.db` (Kubernetes) |
| `ConnectionStrings__DefaultConnection` | String de conexão do SQLite (alternativa) | definida no `appsettings` e no Dockerfile |
| `AzureStorage__ConnectionString` | Connection string da conta de armazenamento das filas. Vazia, usa o Azurite (`UseDevelopmentStorage=true`) | vazia |
| `MongoDb__ConnectionString` | String de conexão do MongoDB | `mongodb://localhost:27017` |
| `MongoDb__Database` | Nome do banco no MongoDB | `fiap_catalog` |
| `MongoDb__EventosCollection` | Nome da coleção de eventos | `eventos_catalogo` |
| `Redis__ConnectionString` | Endereço do Redis (por exemplo `redis:6379`). Vazio, usa cache em memória local | vazio (`redis:6379` no compose e `redis-svc:6379` no Kubernetes) |
| `Redis__TtlSegundos` | Tempo de vida de cada entrada do cache, em segundos | `60` |

## Fluxo de compra e filas do Azure

```
POST /api/Biblioteca ──▶ fila queue-order-placed ──▶ API de pagamentos
                                                         │ aprova ou reprova
                                                         ▼
 biblioteca do usuário ◀── Catalog ◀── fila catalogo-payment-processed-event
```

| Fila | Quem publica | Quem consome | Para que serve |
|---|---|---|---|
| `queue-order-placed` | Catálogo | API de pagamentos | Pede a aprovação do pagamento |
| `catalogo-payment-processed-event` | API de pagamentos | Catálogo | Resultado do pagamento. Se aprovado, o jogo entra na biblioteca |
| `catalogo-payment-processed-event-poison` | Catálogo | (ninguém) | Mensagens inválidas ou que falharam 5 vezes |

As filas são criadas automaticamente. O catálogo consulta a fila a cada 2 segundos, e uma mensagem só sai dela depois de processada com sucesso. Se o processamento falhar, ela volta para a fila e é tentada de novo, até 5 vezes.

**Formato da mensagem de pagamento processado** (JSON em texto puro):

```json
{
  "Key": "3f2b8f0e-1c1a-4c1e-9d55-0a7c3c1d9a11",
  "Event": "PaymentProcessedEvent",
  "Data": {
    "IdUsuario": 1,
    "Nome": "Maria Silva",
    "Email": "maria@exemplo.com",
    "IdJogo": 1,
    "Preco": 99.9,
    "StatusPagamento": "Aprovado"
  }
}
```

`StatusPagamento` aceita `Aprovado`/`Reprovado` (ou `1`/`2`). Reprovado não altera a biblioteca.

**Testando sem a API de pagamentos**

1. Cadastre um jogo (`POST /api/Jogo`) e anote o `id`.
2. Abra o [Azure Storage Explorer](https://azure.microsoft.com/products/storage/storage-explorer/) e conecte por *Connection string* com a string do Azurite do passo "Executando sem container" (ou da conta real do Azure).
3. Em *Queues → catalogo-payment-processed-event*, use **Add message** e cole o JSON acima, com o `IdJogo` do jogo cadastrado.
4. Em até 2 segundos, o jogo aparece em `GET /api/Biblioteca`, e os logs mostram `Mensagem recebida`.

**Conta real do Azure:** informe a connection string em `AzureStorage__ConnectionString`. Ela está no portal em *Conta de armazenamento → Segurança + rede → Chaves de acesso → Cadeia de conexão*. Use a mesma conta das outras APIs, para a API de pagamentos enxergar as mesmas filas.

## Eventos no MongoDB

Cada operação importante gera um documento na coleção `eventos_catalogo` (banco `fiap_catalog`):

| Tipo | Quando é gravado |
|---|---|
| `JogoCriado` | Após cadastrar um jogo |
| `JogoAlterado` | Após alterar um jogo |
| `CompraRealizada` | Após uma compra direta (`POST /api/Jogo/Comprar`) |
| `PedidoRealizado` | Após publicar o pedido na fila (`POST /api/Biblioteca`) |
| `PagamentoAprovado` | Quando o pagamento é aprovado e o jogo entra na biblioteca |
| `PagamentoReprovado` | Quando o pagamento é reprovado |

A coleção tem índices por data, jogo, usuário e tipo. O campo `Detalhes` tem formato livre (preço, nome, chave do pedido etc.).

**Consultando pela API** (perfil `Administrador`)

```
GET /api/Evento?tipo=PagamentoAprovado&idJogo=1&idUsuario=1&de=2026-12-01&ate=2026-12-31&offSet=0&limit=50
```

Todos os filtros são opcionais. O `limit` aceita de 1 a 200 e o resultado vem do mais recente para o mais antigo.

**Consultando pelo terminal**

```bash
# Docker Compose
docker exec mongo-catalog mongosh fiap_catalog --quiet --eval "db.eventos_catalogo.find().sort({DataHora:-1}).limit(5).toArray()"

# Kubernetes
kubectl exec deploy/mongodb-deployment -- mongosh fiap_catalog --quiet --eval "db.eventos_catalogo.find().sort({DataHora:-1}).limit(5).toArray()"
```

**Consultando pelo MongoDB Compass (interface gráfica)**

1. Instale o [MongoDB Compass](https://www.mongodb.com/products/tools/compass).
2. No Docker Compose, conecte em `mongodb://localhost:27018`.
3. No Kubernetes, abra o túnel e conecte em `mongodb://localhost:27017` (use outra porta local, como `27018:27017`, se a 27017 já estiver ocupada):

   ```bash
   kubectl port-forward svc/mongodb-svc 27017:27017
   ```

4. Abra o banco `fiap_catalog` e a coleção `eventos_catalogo`.

## Cache com Redis

As consultas `GET /api/Jogo` (lista) e `GET /api/Jogo/{id}` são guardadas no Redis por 60 segundos (`Redis__TtlSegundos`). A primeira chamada vai ao SQLite, e as seguintes, com os mesmos parâmetros, saem do Redis.

- **Invalidação:** ao cadastrar (`POST /api/Jogo`) ou alterar (`PUT /api/Jogo/{id}`) um jogo, todas as consultas de jogos são invalidadas. A API troca um "número de versão" que faz parte da chave, e as entradas antigas expiram sozinhas.
- **Resiliência:** se o Redis cair, a API consulta o banco normalmente e só registra um aviso no log.
- **Sem Redis configurado:** a API usa um cache em memória do próprio processo. Funciona, mas não é compartilhado entre réplicas.
- Só o resultado das consultas é cacheado. Jogo inexistente (erro 400) nunca entra no cache.

**Vendo o cache funcionando**

```bash
# Docker Compose
docker exec redis-catalog redis-cli --scan --pattern "fiap-catalog:*"
docker exec redis-catalog redis-cli ttl "fiap-catalog:catalogo:jogos:0:lista::0:50"

# Kubernetes
kubectl exec deploy/redis-deployment -- redis-cli --scan --pattern "fiap-catalog:*"
```

1. Chame `GET /api/Jogo` duas vezes. As chaves `fiap-catalog:catalogo:jogos:<versão>:lista:...` aparecem no Redis.
2. Faça um `POST /api/Jogo` e chame o `GET` de novo: a versão na chave muda, e a lista já traz o jogo novo.

## Docker: build e publicação da imagem

O `Dockerfile` usa **multi-stage build** (SDK 8.0 para compilar e runtime ASP.NET 8.0 na imagem final) e roda com o usuário não-root `app`, na porta `8082`. O banco `catalog_data_base.db` é copiado para dentro da imagem, em `/app/database`.

O contexto de build é a **pasta `src`** (a que contém `Fiap.Catalog.Api`, `Fiap.Catalog.Domain` e `Fiap.Catalog.Infra`):

```bash
cd src
docker build -f Fiap.Catalog.Api/Dockerfile -t <seu-usuario-dockerhub>/src-api-catalog:v2 .
docker login
docker push <seu-usuario-dockerhub>/src-api-catalog:v2
```

> No Windows, use `Fiap.Catalog.Api\Dockerfile` (barra invertida) se o terminal reclamar do caminho.

Use uma **tag nova a cada publicação** (`v2`, `v3`...). Com a mesma tag, o Kubernetes pode continuar usando a imagem antiga.

## Executando no Kubernetes

### Passo 1: Secret com a conta do Azure Storage

O Deployment lê a connection string da fila de um Secret que **não está versionado** (a string contém a chave da conta). É o **mesmo Secret** da API de usuários: se você já o criou no cluster, pule este passo. Sem ele, o pod fica em `CreateContainerConfigError`.

A forma mais segura é copiar a string para a área de transferência (portal do Azure → *Chaves de acesso* → *Cadeia de conexão* → copiar) e ler dela:

```powershell
# Windows (PowerShell)
$cs = (Get-Clipboard -Raw).Trim()
kubectl create secret generic azure-storage-credentials --from-literal=connection-string="$cs"
Remove-Variable cs
```

```bash
# Linux / macOS (cole a string quando o terminal pedir)
read -rs CS
kubectl create secret generic azure-storage-credentials --from-literal=connection-string="$CS"
unset CS
```

> O nome da chave precisa ser exatamente `connection-string`, porque é ele que o `03-deployment-catalog.yaml` usa. Sem uma conta do Azure, crie o Secret com um valor qualquer (por exemplo `UseDevelopmentStorage=true`): a API funciona e só registra no log que não conseguiu acessar a fila.

### Passo 2: Ajuste a imagem

Em `k8s/03-deployment-catalog.yaml`, troque a imagem pela que você publicou (ou mantenha a do repositório, se ela for pública):

```yaml
image: <seu-usuario-dockerhub>/src-api-catalog:v2
```

### Passo 3: Aplique os manifestos

```bash
kubectl apply -f k8s/
kubectl get pods,svc
```

Os arquivos são aplicados em ordem alfabética (por isso os números).

| Arquivo | Recurso | Descrição |
|---|---|---|
| `01-secret-catalog-database.yaml` | Secret `catalog-data-base-credentials` | Caminho do banco SQLite (`SQLITE_URL`) |
| `02-secret-catalog-key.yaml` | Secret `catalog-key-credentials` | Chave do JWT (`Jwt__Key`), igual à da API de usuários |
| `03-deployment-catalog.yaml` | Deployment `catalog-api-deployment` | API na porta 8082, com readiness probe TCP |
| `04-svc-catalog-api.yaml` | Service `catalog-api` | `ClusterIP`, porta **8092** para o container 8082 |
| `05-mongodb.yaml` | Deployment `mongodb-deployment` e Service `mongodb-svc` | MongoDB 7 dentro do cluster, porta 27017 |
| `06-redis.yaml` | Deployment `redis-deployment` e Service `redis-svc` | Redis 7 (cache), porta 6379, sem persistência |
| *(criado no passo 1)* | Secret `azure-storage-credentials` | Connection string do Azure Storage |

> **MongoDB compartilhado:** o `05-mongodb.yaml` é igual ao do repositório da API de usuários. Se você já o aplicou lá, aplicar de novo não muda nada, e as duas APIs usam o mesmo servidor com bancos separados (`fiap_users` e `fiap_catalog`).

### Passo 4: Verifique

```bash
kubectl get pods                                  # catalog-api, mongodb e redis em 1/1 Running
kubectl logs deploy/catalog-api-deployment --tail=30
kubectl exec deploy/catalog-api-deployment -- printenv MongoDb__ConnectionString   # mongodb://mongodb-svc:27017
```

O log deve mostrar `Consumidor da fila 'catalogo-payment-processed-event' iniciado.`

### Passo 5: Acesse da sua máquina

O Service é `ClusterIP`, então só existe dentro do cluster. Abra um túnel e deixe o terminal aberto:

```bash
kubectl port-forward svc/catalog-api 8092:8092
```

Swagger: http://127.0.0.1:8092/swagger/index.html

### Atualizando a API depois de uma alteração

```bash
cd src
docker build -f Fiap.Catalog.Api/Dockerfile -t <seu-usuario-dockerhub>/src-api-catalog:v3 .
docker push <seu-usuario-dockerhub>/src-api-catalog:v3
kubectl set image deployment/catalog-api-deployment container-catalog-api=<seu-usuario-dockerhub>/src-api-catalog:v3
kubectl rollout status deployment/catalog-api-deployment
```

Atualize também a tag no `03-deployment-catalog.yaml`, para um `kubectl apply` futuro não voltar para a imagem antiga.

### Removendo tudo

```bash
kubectl delete -f k8s/
```

Isso também remove o MongoDB, que a API de usuários pode estar usando. Para remover só o catálogo, apague os arquivos `01` a `04` (e o `06-redis.yaml`, que só o catálogo usa). O Secret `azure-storage-credentials` precisa ser apagado à parte.

### Comunicação entre serviços no cluster

Dentro do cluster os serviços se encontram pelo **nome do Service**:

| Serviço | Endereço no cluster | Porta do container |
|---|---|---|
| users-api | `http://users-api:8091` | 8081 |
| catalog-api | `http://catalog-api:8092` | 8082 |
| mongodb-svc | `mongodb-svc:27017` | 27017 |
| redis-svc | `redis-svc:6379` | 6379 |
| notifications-api | `http://notifications-api:9093` | 8083 |
| payments-api | `http://payments-api:8094` | 8084 |

> Para simular o fluxo completo da plataforma é preciso subir também as APIs de usuários, pagamentos e notificações (cada uma em seu repositório).

## API Gateway (Kong), opcional

Se a API for exposta por um Kong, use estes dados:

| Item | Valor |
|---|---|
| Upstream do Service | `http://catalog-api:8092` (dentro do cluster) ou `http://host.docker.internal:8092` (Kong no Docker e `port-forward` ativo) |
| Rota | `Paths: /catalog-api`, com `strip_path` ligado |
| Plugin JWT, algoritmo | `HS256` |
| Plugin JWT, `key_claim_name` | `iss` (o **nome** da claim) |
| Credencial do consumer, `Key` | `Fiap.Cloud.Games` (o **valor** do `iss`, igual a `Jwt:Issuer`) |
| Credencial do consumer, `Secret` | o mesmo valor de `Jwt:Key` das APIs |
| Plugin JWT, `claims_to_verify` | `exp` |

## Problemas comuns

| Sintoma | Causa provável | O que fazer |
|---|---|---|
| **401** com um token que acabou de ser gerado | `Jwt__Key` ou `Jwt__Issuer` diferentes entre a API de usuários e a de catálogo, ou token expirado (30 min) | Use a mesma chave nas duas APIs, e envie `Bearer <token>` |
| **403** em `/api/Jogo` ou `/api/Evento` | O usuário tem perfil `Usuario` | Use um token de `Administrador` |
| `GET /api/Evento` devolve **500** | A API não alcança o MongoDB (timeout de 3 s) | Confira o pod do Mongo e `MongoDb__ConnectionString`. O log mostra `localhost:27017` quando a variável não foi definida |
| Log com `Cache indisponível` | Redis fora do ar ou `Redis__ConnectionString` errada | A API segue funcionando pelo banco. Suba o Redis e confira o endereço (`redis:6379` no compose, `redis-svc:6379` no cluster) |
| Alterei um jogo e o `GET` ainda mostra o valor antigo | A alteração foi feita direto no banco, sem passar pela API, ou há outra réplica com cache em memória | Espere o TTL (60 s) ou use Redis compartilhado |
| Log com `Falha ao gravar o evento ... Connection refused` | MongoDB fora do ar, ou a API apontando para `localhost` dentro do container | Suba o Mongo e defina `MongoDb__ConnectionString` |
| Log com `Falha ao consultar a fila` ou `Falha ao enviar mensagem para a fila` | Azurite ou conta do Azure inacessíveis | Suba o Azurite (`docker compose up -d azurite`) ou confira `AzureStorage__ConnectionString` |
| Fiz o pedido, mas o jogo não aparece na biblioteca | A API de pagamentos não publicou em `catalogo-payment-processed-event`, ou o pagamento foi reprovado | Veja a fila e os eventos `PedidoRealizado` e `PagamentoAprovado` em `/api/Evento` |
| Mensagem foi parar em `catalogo-payment-processed-event-poison` | JSON inválido, ou falha repetida (por exemplo, `IdJogo` que não existe no catálogo) | Veja o log da API, corrija e reenvie a mensagem para a fila principal |
| Pod em `CreateContainerConfigError` | O Secret `azure-storage-credentials` não existe, ou a chave não se chama `connection-string` | Recrie o Secret como no passo 1 do Kubernetes |
| Pod em `ImagePullBackOff` | A imagem ou a tag não existe no Docker Hub, ou o repositório é privado | Confira o `docker push` e o nome da imagem no Deployment |
| `docker build`: `catalog_data_base.db: not found` | Build rodado fora da pasta `src`, ou `.db` ausente | Rode da pasta `src` e confira `src/Fiap.Catalog.Infra/catalog_data_base.db` |
| `docker build`: `COPY Fiap.Catalog.Api/...: not found` | Contexto de build errado | O último argumento do comando (o `.`) deve ser a pasta `src` |
| `kubectl apply -f k8s/...: path does not exist` | Comando rodado na pasta errada | Rode na raiz do repositório, a pasta que contém `k8s` |
| `docker compose up`: porta já em uso | Outro container usa a 8082, 27018 ou 10002 | Pare o outro container ou mude a porta no `docker-compose.yml` |
| `Unable to listen on port ...: bind` | Porta em uso (port-forward antigo) | Encerre o processo `kubectl` anterior ou use outra porta local |
| `Endpoints` do Service como `<none>` | O pod não está `Ready` | `kubectl describe pod` e confira o selector `app: svc-catalog-api` |
| Erro de acesso ao banco SQLite | Caminho do `.db` incorreto | Rode o `dotnet run` dentro de `Fiap.Catalog.Api` e confira `SQLITE_URL` |
| PowerShell bloqueia scripts ao abrir | Política de execução | `Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned` |

## Pontos de atenção

Este é um projeto acadêmico. Antes de usar algo parecido em produção, revise:

- **API de pagamentos ainda em RabbitMQ:** o catálogo agora usa o Azure Storage Queue, mas a API de pagamentos precisa ser adaptada para ler `queue-order-placed` e publicar o resultado em `catalogo-payment-processed-event` (e em `notificacao-payment-processed-event`, para as notificações). Até lá, simule o pagamento como mostrado em [Fluxo de compra](#fluxo-de-compra-e-filas-do-azure).
- **Entrega "pelo menos uma vez":** se uma mensagem de pagamento for entregue duas vezes, o jogo pode entrar duas vezes na biblioteca. Para evitar, deixe a inclusão idempotente (por exemplo, checando `IdUsuario` e `IdJogo` antes de gravar).
- **Compra direta:** `POST /api/Jogo/Comprar` grava na biblioteca sem passar pelo pagamento e só aceita `Administrador`.
- **Segredos no repositório:** a chave de demonstração do JWT (`A506DE7F-...`) está no `appsettings.Development.json`, nos manifestos do Kubernetes e no código. Em produção, gere uma chave própria e crie o Secret por `kubectl create secret`, sem versionar.
- **Connection string do Azure:** nunca versione a string real (ela dá acesso à conta). O `docker-compose.yml` só traz a chave pública conhecida do Azurite, que serve apenas ao emulador.
- **Dados não persistem no cluster:** o SQLite vai dentro da imagem, e o MongoDB usa `emptyDir`. O Redis é só cache e não persiste. Os dados se perdem quando o pod é recriado. Para persistir, use PersistentVolumeClaim.
- **Ambiente `Development` fixo:** o Dockerfile e o Deployment definem `ASPNETCORE_ENVIRONMENT=Development`, o que mantém o Swagger ligado. Em produção, use `Production`.
- **Imagem com tag fixa:** evite `:latest` com `imagePullPolicy: Always`, que dificulta o rollback.
- **MongoDB sem senha:** adequado para o laboratório, já que só é acessível dentro do cluster ou pelo túnel. Não exponha a porta do Mongo na internet.

## Licença

Veja o arquivo [LICENSE](LICENSE).
