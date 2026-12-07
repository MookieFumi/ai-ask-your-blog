# ask-your-blog

RAG assistant over the posts of [mookiefumi.com](https://mookiefumi.com). It answers with the blog's content, cites the post URL and says "I don't know" when there is no evidence.

Stack: .NET 10, Aspire, PostgreSQL + pgvector, Microsoft.Extensions.AI, local Ollama embeddings.

## Layout

- `src/AskYourBlog.AppHost`: Aspire AppHost (Postgres with pgvector, Ollama, persistent volumes).
- `src/AskYourBlog.Api`: ingestion, chunking, retrieval, chat with provider fallback and the `/api/v1` endpoints (`ask`, `search`, `ingest`), plus OpenAPI and Scalar in development.
- `src/AskYourBlog.Evaluation`: golden set runner.
- `src/AskYourBlog.Tests`: unit tests.
- `src/AskYourBlog.slnx`: the solution.
- `golden/`: the golden set.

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
```

Only these two are required. The remote chat provider is optional: the AppHost wires it only when `chat-endpoint`, `chat-model` and `chat-api-key` are all set (Groq: `https://api.groq.com/openai/v1`, OpenRouter: `https://openrouter.ai/api/v1`). Without them only local Ollama answers.

```bash
dotnet run --project src/AskYourBlog.AppHost
```

In VS Code, the `AppHost [http]` and `AppHost [https]` launch configurations do the same.

Open the Aspire dashboard (the URL is printed in the console) and wait until `api` is running. The `api` resource has a **Scalar** link: the interactive API page is at `/scalar/v1` and the OpenAPI document at `/openapi/v1.json` (development only).

If the .NET SDK was installed outside the default location (for example with dotnetup), set `DOTNET_ROOT` so the native AppHost executable finds it. The Kestrel warning about the developer certificate is harmless locally on Linux: use the `http` endpoint.

Ingestion is not automatic (about 5 minutes on a modest machine). The second run should change nothing:

```bash
curl -X POST http://localhost:<api-port>/api/v1/ingest -H "X-Admin-Key: <your admin key>"
```

Ask, or only retrieve with scores (used to calibrate `Rag:MinScore`):

```bash
curl -X POST http://localhost:<api-port>/api/v1/ask -H "Content-Type: application/json" -d '{"question":"How do I use Directory.Packages.props in NuGet?"}'
curl -X POST http://localhost:<api-port>/api/v1/search -H "Content-Type: application/json" -d '{"question":"How do I use Directory.Packages.props in NuGet?"}'
```

## Evaluation

`golden/golden.v1.jsonl` holds 20 draft questions (15 answerable, 3 without an answer in the published posts, 2 with exact terms). It is a draft: review the questions and expected posts before trusting the numbers.

With the API running and the index populated:

```bash
dotnet run --project src/AskYourBlog.Evaluation -- http://localhost:<api-port> golden/golden.v1.jsonl
```

In VS Code use the `Evaluation (golden set)` launch configuration; it asks for the API URL. It reports recall@k, citation hit rate, abstention accuracy, citation validity and the score gap used to calibrate `Rag:MinScore`.

## Status

Verified by hand on a developer machine: it starts, ingests, answers and abstains when the blog has no evidence. The golden set numbers and `Rag:MinScore` are not calibrated yet.
