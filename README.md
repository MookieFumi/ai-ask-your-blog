# ai-ask-your-blog

RAG assistant over the posts of [mookiefumi.com](https://mookiefumi.com). It answers with the blog's content, cites the post URL and says "I don't know" when there is no evidence.

Stack: .NET 10, Aspire 17, PostgreSQL + pgvector, Microsoft.Extensions.AI 11, Npgsql 11, local Ollama embeddings. Chat runs on a local Ollama model, or on a remote OpenAI-compatible provider (Groq, OpenRouter) with the local model as fallback.

## Layout

- `src/AskYourBlog.AppHost`: Aspire AppHost (Postgres with pgvector, Ollama, persistent volumes). Resources: `postgres`, `blog-db`, `ollama`, `local-chat-model` (llama3.2:3b), `local-embedding-model` (nomic-embed-text), `api` and, when the remote chat is configured, `remote-chat` (an informational external resource without health check).
- `src/AskYourBlog.Api`: ingestion, chunking, retrieval, chat with provider fallback and the `/api/v1` endpoints (`ask`, `search`, `ingest`), plus OpenAPI and Scalar in development.
- `src/AskYourBlog.Evaluation`: golden set runner.
- `src/AskYourBlog.Tests`: unit tests.
- `src/AskYourBlog.slnx`: the solution.
- `golden/`: the golden set.
- `global.json`: pins the .NET SDK (10.0.404, rolling forward within 10.0).
- `.vscode/launch.json`: launch configurations for the AppHost (http, https) and the golden set runner.

## Posts source

Astro posts in `src/content/posts/yyyy-mm-dd-slug.md|mdx` of the blog repository. Only posts with `published: true` (or no flag) and without `noindex: true` are indexed. The public URL is `/{file name without extension}`.

## Run it

Prerequisites: .NET 10 SDK (pinned in `global.json`), Docker running, a local clone of the blog repository, and about 3 GB of disk for the Ollama models (`llama3.2:3b`, `nomic-embed-text`). On a CPU-only machine the first start is slow and answers take a while.

```bash
dotnet build src/AskYourBlog.slnx
dotnet test src/AskYourBlog.slnx
```

Set the AppHost parameters once with user secrets:

```bash
cd src/AskYourBlog.AppHost
dotnet user-secrets set "Parameters:posts-dir" "<path-to-blog>/src/content/posts"
dotnet user-secrets set "Parameters:admin-key" "<any-long-random-string>"
dotnet user-secrets set "Parameters:postgres-password" "<any-password>"
```

`postgres-password` is set explicitly on purpose: the database lives in the persistent volume `askyourblog-pgdata`, which keeps the password it was created with. If the password changes (or Aspire generates a new one), Postgres answers `password authentication failed for user "postgres"`. To recover without losing the index, put the original password back in the secret; to start over, delete the volume (`docker volume rm askyourblog-pgdata`, with the AppHost stopped) and ingest again.

Only these three are required. The remote chat provider is optional: the AppHost wires it only when `chat-endpoint`, `chat-model` and `chat-api-key` are all set (Groq: `https://api.groq.com/openai/v1`, OpenRouter: `https://openrouter.ai/api/v1`). Set them the same way with `dotnet user-secrets set "Parameters:chat-endpoint" ...`. Without them only local Ollama answers; with them the remote provider goes first and local Ollama is the fallback.

```bash
dotnet run --project src/AskYourBlog.AppHost
```

In VS Code, the `AppHost [http]` and `AppHost [https]` launch configurations do the same. Parameters not set in user secrets are asked for in the Aspire dashboard.

Open the Aspire dashboard (the URL is printed in the console) and wait until `api` is running. The `api` resource has a **Scalar** link: the interactive API page is at `/scalar/v1` and the OpenAPI document at `/openapi/v1.json` (development only).

If the .NET SDK was installed outside the default location (for example with dotnetup), set `DOTNET_ROOT` so the native AppHost executable finds it.

### HTTP or HTTPS

The AppHost has two launch profiles, `http` and `https` (`dotnet run --project src/AskYourBlog.AppHost --launch-profile https`, or the `AppHost [http]` and `AppHost [https]` configurations in VS Code). `https` serves the Aspire dashboard (and the API) over TLS with the ASP.NET Core development certificate; `http` needs no certificate.

- **Use `http` for local work.** Nothing here handles secrets that travel over a network: the API, the database and Ollama all run on your machine. The `curl` commands, Scalar and the evaluation runner work the same.
- **Use `https` only if you need TLS locally.** Create and trust the certificate first with `dotnet dev-certs https --trust`.
- **The warning.** Kestrel logs `The ASP.NET Core developer certificate is only trusted by some clients` when the certificate exists but is not trusted system-wide. On Linux `dotnet dev-certs https --trust` only trusts it for some clients (.NET and OpenSSL based ones); browsers such as Chrome or Firefox keep their own stores and still complain. The warning is harmless and you can ignore it if you use `http`. For a browser, import the certificate by hand (`dotnet dev-certs https --export-path <file> --format Pem --no-password` and add it to the browser's certificate store).
- **Production.** There is no deployment yet. When there is, TLS is terminated by the host, not by the development certificate.

Ingestion is not automatic (about 5 minutes on a modest CPU-only machine). It is incremental: a second run only processes posts that changed. Take the API port from the `api` resource in the dashboard (Scalar and `POST /api/v1/ingest` work from there too):

```bash
curl -X POST http://localhost:<api-port>/api/v1/ingest -H "X-Admin-Key: <your admin key>"
```

Ask, or only retrieve with scores (used to calibrate `Rag:MinScore`):

```bash
curl -X POST http://localhost:<api-port>/api/v1/ask -H "Content-Type: application/json" -d '{"question":"How do I use Directory.Packages.props in NuGet?"}'
curl -X POST http://localhost:<api-port>/api/v1/search -H "Content-Type: application/json" -d '{"question":"How do I use Directory.Packages.props in NuGet?"}'
```

## Evaluation

`golden/golden.v1.jsonl` holds 56 draft questions (43 answerable, 13 without an answer in the published posts; they include questions that combine two posts, exact terms, English questions and questions about topics that only exist in unpublished posts). It is a draft: review the questions and expected posts before trusting the numbers.

With the API running and the index populated:

```bash
dotnet run --project src/AskYourBlog.Evaluation -- http://localhost:<api-port> golden/golden.v1.jsonl
```

Without arguments the URL defaults to `http://localhost:5136`, the API's own `http` profile, which is not necessarily the port Aspire assigns, so pass the one in the dashboard. In VS Code use the `Evaluation (golden set)` launch configuration; it asks for the API URL. It reports recall@k, citation hit rate, abstention accuracy, citation validity and the score gap used to calibrate `Rag:MinScore`.

## Retrieval

Each chunk is embedded as `Post title > Section` followed by its text. A question fetches `Rag:Candidates` chunks (24), then keeps at most `Rag:MaxPerPost` per post (2) up to `Rag:Top` (6) in ranking order, so a question that needs two posts sees both. These values are in `appsettings.json`. After changing them, or the chunking, run the ingestion again (delete the volume or bump the collection version suffix when the chunks change) and run the golden set to compare.

## Dependencies

All direct packages are on their latest stable version. `Microsoft.AspNetCore.OpenApi` stays on 10.0.x because its 11.x release targets net11.0 only. There are no overrides or pins of transitive packages.

## Status

Verified by hand on a developer machine: it starts, ingests, answers and abstains when the blog has no evidence. The golden set numbers and `Rag:MinScore` are not calibrated yet.
