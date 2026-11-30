# Sistema de Gestão Financeira — POO (.NET 10 + Kafka + Angular)

Software de gestão financeira pessoal com backend em **C# / .NET 10** em **Clean Architecture** (camadas Domain, Application, Persistence, Infrastructure e Api), **Apache Kafka** para ingestão assíncrona de lançamentos, **Angular 22** no frontend e **PostgreSQL**.

> A versão anterior do backend (Java 17 / Quarkus) continua na branch `main`. A API .NET mantém exatamente as mesmas rotas, JSONs e códigos HTTP, por isso o Angular funciona sem alterações.

## Arquitetura do Backend (`backend/Financeiro.sln`)

| Projeto | Papel |
| :--- | :--- |
| `Financeiro.Domain` | Entidades (`Usuario`, `Conta`, `Categoria`, `Transacao`), enums, exceções de negócio, DTOs/eventos e interfaces de services e repositórios. Não depende de nenhum framework. |
| `Financeiro.Application` | Regras de negócio (`AuthService`, `ContaService`, `CategoriaService`, `TransacaoService`, `DashboardService`) e registro de erros. Depende só das interfaces do Domain. |
| `Financeiro.Persistence` | EF Core + Npgsql: `AppDbContext` mapeado sobre `database/financeiro.sql`, repositório genérico (`IRepositoryBase<T>`), `UnitOfWork` (transações) e migrations. |
| `Financeiro.Infrastructure` | Integrações: produtor/consumidor Kafka (Confluent.Kafka) e hash de senha BCrypt. |
| `Financeiro.Api` | Controllers finas, autenticação JWT em cookie HttpOnly, tratamento central de erros (`ErroApi` + `LogErroActionFilter`), rate limit, CORS, cabeçalhos de segurança e `/health`. |
| `Financeiro.Common` | Utilitários transversais (serialização segura para log). |
| `Financeiro.Tests` | xUnit + NSubstitute: testes unitários dos services e teste ponta a ponta da API. |

Conceitos de POO aplicados: encapsulamento das regras nos services, abstração por interfaces (inversão de dependência: a Application depende de `IRepositoryBase<T>`, `IPasswordHasher` e `ITransacaoEventPublisher`, não de EF/BCrypt/Kafka), polimorfismo nas implementações injetadas (ex.: publisher Kafka em produção e publisher em memória nos testes), herança nas controllers (`FinanceiroControllerBase`) e hierarquia de exceções de negócio.

## Funcionalidades
- **Autenticação JWT via cookie HttpOnly** (`POST /auth/register`, `POST /auth/login`, `POST /auth/logout`, `GET /auth/me`).
- **Dashboard**: saldo geral, total de receitas e despesas, saldo por conta e últimas movimentações.
- **Contas e Categorias**: CRUD completo, com bloqueio de exclusão quando há lançamentos vinculados.
- **Transações e transferências via Kafka**: `POST /Transacao` e `POST /Transacao/transferencia` publicam eventos no tópico `financeiro-transacoes` (`202 Accepted`); um consumidor grava no banco de forma idempotente (mesmo evento nunca grava duas vezes).
- **Filtros**: por conta, categoria, tipo, período e busca textual.

## Segurança
- Sessão em cookie `access_token` **HttpOnly** (o JavaScript não lê o token), `SameSite=Lax` e `Secure` automático quando o acesso é por HTTPS.
- JWT HS256 com chave vinda **só** de variável de ambiente (`Jwt__Secret`, ≥ 32 bytes). A API não sobe em produção com a chave de exemplo. Nenhuma chave fica no repositório.
- Todo endpoint exige login (exceto cadastro, login e logout); o id do usuário vem sempre do token (um usuário não acessa dados de outro).
- Rate limit no login/cadastro, CORS restrito às origens configuradas, consultas 100% parametrizadas (EF Core).

## Configuração Local (sem versionar senhas)
Crie `backend/Financeiro.Api/appsettings.Development.json` (ignorado pelo Git):
```json
{
  "ConnectionStrings": { "DefaultConnection": "Host=localhost;Port=5432;Database=dev_financeiro;Username=postgres;Password=<senha>" },
  "Jwt": { "Secret": "<chave aleatória de 32+ bytes>" },
  "Kafka": { "BootstrapServers": "localhost:9092" }
}
```
Ou use variáveis de ambiente: `ConnectionStrings__DefaultConnection`, `Jwt__Secret`, `Kafka__BootstrapServers` (também são aceitas as antigas `DB_URL`, `DB_USERNAME`, `DB_PASSWORD` e `KAFKA_BOOTSTRAP_SERVERS`).

As tabelas são criadas na primeira subida da API (migration `BaselineFinanceiro`, que usa o mesmo script de `backend/database/financeiro.sql` e não altera um banco já existente).

## Como executar
1. **Kafka** (na raiz do projeto):
   ```bash
   docker compose up -d
   ```
   *(O PostgreSQL `dev_financeiro` deve estar rodando na porta `5432`.)*
2. **Backend** (porta `8080`):
   ```bash
   cd backend
   dotnet run --project Financeiro.Api
   ```
3. **Frontend** (porta `4200`):
   ```bash
   cd frontend
   npm install
   npm start
   ```
4. **Testes do backend**:
   ```bash
   cd backend
   dotnet test
   ```

Deploy (Docker/VPS): veja [`DEPLOY.md`](DEPLOY.md).
