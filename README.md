# Clio

Registro pessoal de livros, filmes e séries, com estética de antiguidade clássica.

- **Produto e decisões:** [`docs/`](docs/README.md)
- **Stack e arquitetura:** [`docs/10-stack-e-arquitetura.md`](docs/10-stack-e-arquitetura.md)

## Estrutura

```
api/     Web API ASP.NET Core (.NET 10) + EF Core + PostgreSQL
web/     Front Next.js + Tailwind
infra/   Docker Compose para desenvolvimento local
docs/    Documentação de produto
```

## Rodando localmente

Pré-requisitos: .NET SDK 10, Node 22 + pnpm, Docker.

```bash
# 1. Serviços de apoio: Postgres (porta 5434), Mailpit (http://localhost:8025) e SeaweedFS (S3, porta 8334)
docker compose -f infra/docker-compose.yml up -d

# 2. API: aplica as migrações e sobe em http://localhost:5080
cd api
dotnet tool restore
dotnet ef database update -p src/Clio.Infrastructure -s src/Clio.Api
dotnet run --project src/Clio.Api --launch-profile http

# 3. Web (em outro terminal): http://localhost:3000
cd web
cp .env.example .env.local
pnpm install
pnpm dev
```

Endpoints úteis em dev: `GET /health` (também `/health/vivo` e `/health/pronto`), `GET /v1/status`, `GET /openapi/v1.json`.

## Testes

```bash
cd api && dotnet test      # unitários + integração (Postgres real via Testcontainers; requer Docker)
cd web && pnpm lint && pnpm typecheck && pnpm build
```

## Nova migração

```bash
cd api
dotnet ef migrations add NomeDaMigracao -p src/Clio.Infrastructure -s src/Clio.Api -o Persistence/Migrations
```

Depois de mudar endpoints na API, regenere os tipos do front com `pnpm api:gen` (com a API rodando).

## Imagens de produção e backups

```bash
docker build -f api/Dockerfile -t clio-api .     # contexto na raiz (usa o .editorconfig)
docker build -t clio-web web
docker build -t clio-backup infra/backup

docker run --rm -e ConnectionStrings__Clio=... clio-api --migrar   # passo de release: aplica as migrações e sai
docker run --rm --env-file backup.env clio-backup backup           # pg_dump para o bucket privado (1x por dia)
docker run --rm --env-file backup.env clio-backup ensaiar          # restaura o último num Postgres temporário e compara
```

Variáveis, segredos (`/run/secrets`) e o que falta para o beta: [docs/10 §7 e §8](docs/10-stack-e-arquitetura.md#7-ambientes-e-hospedagem).
