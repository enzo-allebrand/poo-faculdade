# Deploy — migração do backend Java/Quarkus para .NET 10

O workflow (`.github/workflows/deploy.yml`) continua igual: publica `ghcr.io/enzo-allebrand/financeiro-api` (agora a API .NET,
construída por `backend/Dockerfile`) e `ghcr.io/enzo-allebrand/financeiro-web` (Angular, sem mudanças), e roda
`docker compose pull && docker compose up -d` em `/opt/stack/apps/financeiro` na VPS.

> **Repositório público.** Nenhum segredo vai para o git. A chave do JWT, a senha do banco etc. ficam só em variáveis
> de ambiente / `.env` da VPS (fora do repositório). A API se recusa a subir em produção com a chave de exemplo.

## 1. Antes do deploy — chave privada exposta da versão Java
A versão Java assinava o JWT com `backend/web/src/main/resources/privateKey.pem`, que está **commitada na branch `main`**
(repositório público). Enquanto a API Java estiver no ar, qualquer pessoa pode forjar sessões. A versão .NET não usa
esse arquivo (chave vem de `Jwt__Secret`), então o deploy desta branch resolve. Se a API Java continuar no ar por mais
tempo, gere um novo par de chaves fora do repositório e passe-o por variável/volume.

## 2. Variáveis de ambiente da API

| Variável | Obrigatória | Observação |
| :--- | :--- | :--- |
| `Jwt__Secret` | **sim (nova)** | ≥ 32 bytes aleatórios. Gerar: `openssl rand -base64 48`. |
| `ConnectionStrings__DefaultConnection` | sim* | `Host=<host>;Port=5432;Database=<banco>;Username=<usuario>;Password=<senha>` |
| `DB_URL` / `DB_USERNAME` / `DB_PASSWORD` | sim* | Alternativa aceita (mesmas variáveis da versão Java). Usada só se `ConnectionStrings__DefaultConnection` não existir. Parâmetros da URL `sslmode`, `currentSchema`, `ApplicationName`, `connectTimeout`, `user` e `password` são mantidos; outro parâmetro impede a subida com erro claro (use então a connection string do Npgsql). |
| `Kafka__BootstrapServers` ou `KAFKA_BOOTSTRAP_SERVERS` | sim | Mesmo valor de antes (ex.: `kafka:9092`). |
| `Cors__AllowedOrigins__0` | só se o front estiver em outra origem | Com o Nginx servindo o Angular e a API em `/api` no mesmo domínio, não é necessário. |
| `Jwt__CookieSecure` | não | Padrão automático: cookie `Secure` quando o acesso chega por HTTPS (inclusive pelo proxy, via `X-Forwarded-Proto`). Force `true` se o site for só HTTPS. |
| `Jwt__ExpirationMinutes` | não | Padrão `1440` (24h, como na versão Java). |
| `ForwardedHeaders__ProxiesConfiaveis__0` (`__1`...) | não | IPs/redes (CIDR) do proxy reverso cujo `X-Forwarded-For` é aceito (rate limit e logs por IP real). Padrão: loopback e redes privadas (Docker). Acesso direto à porta da API vindo da internet não consegue forjar o IP. |

\* Uma das duas formas.

Exemplo de `.env` na VPS (`chmod 600`, nunca no git):
```bash
Jwt__Secret=<saida de: openssl rand -base64 48>
ConnectionStrings__DefaultConnection=Host=<host>;Port=5432;Database=<banco>;Username=<usuario>;Password=<senha>
KAFKA_BOOTSTRAP_SERVERS=kafka:9092
```
No `docker-compose.yml` da VPS, o serviço da API precisa de `env_file: .env` (ou das variáveis em `environment:`).
A porta interna continua `8080`.

## 3. Banco de dados
- Na primeira subida, a API roda a migration `BaselineFinanceiro`, que executa o mesmo `CREATE TABLE IF NOT EXISTS`
  de `backend/database/financeiro.sql`. Em banco já existente **não altera nem apaga nada**; só cria a tabela de
  controle `__EFMigrationsHistory`.
- **Conferir o tipo das chaves antes do deploy.** O script cria `id`/FKs como `integer`. Se o banco de produção foi
  criado pelo Hibernate (`schema-management=update`) em vez do script, as colunas podem ser `bigint`:
  ```sql
  SELECT table_name, column_name, data_type
  FROM information_schema.columns
  WHERE table_schema = 'public'
    AND table_name IN ('usuario', 'conta', 'categoria', 'transacao')
    AND column_name IN ('id', 'usuario_id', 'conta_id', 'categoria_id');
  ```
  Se aparecer `bigint`, não faça o deploy ainda: o mapeamento precisa ser ajustado para `long`.
- Senhas: os hashes BCrypt (`$2a$...`) gravados pela versão Java são aceitos pela versão .NET. Ninguém precisa trocar senha.
- Sessões: tokens da versão Java não valem na .NET (chave e algoritmo mudaram). Cada usuário faz login de novo uma vez.

## 4. Frontend (Nginx)
O `frontend/nginx.conf` passou a enviar Content-Security-Policy (só scripts do próprio site), `X-Frame-Options`,
`nosniff`, `Referrer-Policy` e `Permissions-Policy`. O script de tema saiu do `index.html` para `tema-inicial.js` e o
`inlineCritical` do build foi desligado (o `onload` inline que ele gera seria bloqueado pela CSP). Após o deploy,
abra o site e confira no console do navegador se não há avisos de "Content Security Policy".

## 5. Kafka
Mesmo tópico (`financeiro-transacoes`), mesmo grupo (`financeiro-worker`) e mesmo formato JSON do evento. Eventos que
ficaram na fila durante a troca são processados pela versão .NET; o `correlationId` impede gravar duas vezes.
Se o banco estiver fora do ar, o consumidor não descarta o evento: tenta de novo (espera de até 30 s) até gravar.
Evento com erro definitivo (JSON inválido, conta excluída) vai para o log e é ignorado para não travar a fila.

## 6. Conferência pós-deploy
1. `curl https://<dominio>/api/health` → `Healthy` (confere o banco).
2. Login no Angular, abrir Dashboard, criar uma transação e ver aparecer na lista após alguns segundos (Kafka).
3. Logs da API (`docker compose logs -f <servico-api>`): sem erros de conexão com banco/Kafka.

## 7. Rollback
Voltar a imagem da API para o `sha` anterior (`ghcr.io/enzo-allebrand/financeiro-api:<sha-java>`) e `docker compose up -d`.
O banco não foi alterado (só a tabela `__EFMigrationsHistory`, que a versão Java ignora).
