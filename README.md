# TaskFlow API

[![CI](https://github.com/ViniciusGNunes/taskflow/actions/workflows/ci.yml/badge.svg)](https://github.com/ViniciusGNunes/taskflow/actions/workflows/ci.yml)

API REST de tarefas em **.NET 11** com **PostgreSQL**, cache **Redis**, testes de integração com **Testcontainers**, containerização **Docker** e pipeline **CI/CD** no **GitHub Actions** com deploy automático no **Azure Container Apps** via **OIDC**.

## URL em Produção

- **Base URL:** `https://taskflow-api.kindwater-384a0abc.brazilsouth.azurecontainerapps.io`
- **Health Check:** `GET /health`

## Endpoints

| Método | Rota | Descrição |
| --- | --- | --- |
| `GET` | `/health` | Health check da aplicação |
| `GET` | `/tasks` | Lista todas as tarefas (cache de 30s) |
| `POST` | `/tasks` | Cria uma nova tarefa (`{ "title": "..." }`) |
| `PATCH` | `/tasks/{id}/done` | Marca uma tarefa como concluída |

## Como rodar localmente

### Pré-requisitos
- [.NET 11 SDK](https://dotnet.microsoft.com/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

### Subindo tudo com Docker Compose

1. Crie um arquivo `.env` na raiz do repositório:
   ```env
   DB_PASSWORD=troque-esta-senha
   ```
2. Suba a API, o PostgreSQL 17 e o Redis 7:
   ```bash
   docker compose up -d --build
   ```
3. A API estará disponível em `http://localhost:8080` (ex.: `http://localhost:8080/health`).

### Rodando os testes de integração

Com o Docker em execução:
```bash
dotnet test
```
Os testes utilizam `WebApplicationFactory<Program>` com um container real do PostgreSQL (`postgres:17`) gerenciado pelo **Testcontainers**.

## Decisões de Arquitetura

- **Multi-stage build & usuário não-root (`Dockerfile`):** compila na imagem `dotnet/sdk:11.0` e publica apenas os artefatos finais em `dotnet/aspnet:11.0` rodando com `USER $APP_UID` na porta `8080`, reduzindo tamanho da imagem e superfície de ataque.
- **Cache de camadas e NuGet:** restaura dependências a partir do `.csproj` antes de copiar o restante do código e utiliza `packages.lock.json` para cache no GitHub Actions.
- **Cache distribuído com fallback (`Program.cs`):** utiliza Redis (`IDistributedCache`) com expiração de 30 segundos em `GET /tasks` e invalidação em `POST` e `PATCH`. Quando `ConnectionStrings:Redis` não está configurada, utiliza cache em memória automaticamente.
- **Pipeline CI/CD (`.github/workflows/ci.yml`):**
  - `test`: executa `restore`, `build` e `test` em Pull Requests e pushes na `main` (obrigatório via branch protection).
  - `image`: após `test` passar em push na `main`, gera a imagem Docker e publica no GHCR com as tags `:<sha>` e `:latest`.
  - `deploy`: autentica no Azure via **OpenID Connect (OIDC)** sem client secrets armazenados e atualiza o Azure Container App para a imagem do commit (`:<sha>`), permitindo rollback rápido para qualquer commit anterior.
