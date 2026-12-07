# Getting started

Step-by-step guide to run the assistant on your machine for the first time.
**Nothing here has been verified by the author of this guide**: the code has never been built or run against Docker, Postgres or Ollama. Treat every step as "to be confirmed" and report what fails.

## Prerequisites

- .NET 10 SDK (`dotnet --version` prints 10.x).
- Docker Desktop (or another container runtime supported by Aspire) running.
- Aspire CLI is optional; `dotnet run` on the AppHost also works.
- A local clone of the blog repository (`mookiefumi.github.io`). The ingestion reads `src/content/posts` from it.
- About 3 GB free disk for the Ollama models (`llama3.2:3b` and `nomic-embed-text`). On a CPU-only 16 GB machine the first answers can take tens of seconds.

## 1. Build and test

```bash
dotnet build src/AskYourBlog.slnx
dotnet test src/AskYourBlog.slnx
```

If either fails, stop here and send the output: the unit tests do not need Docker.

## 2. Configure the AppHost parameters

The AppHost declares these parameters. Set them once with user secrets so Aspire does not ask for them on every run:

```bash
cd src/AskYourBlog.AppHost
dotnet user-secrets set "Parameters:posts-dir" "<path-to-blog>/src/content/posts"
dotnet user-secrets set "Parameters:admin-key" "<any-long-random-string>"
dotnet user-secrets set "Parameters:chat-endpoint" ""
dotnet user-secrets set "Parameters:chat-model" ""
dotnet user-secrets set "Parameters:chat-api-key" ""
```

Leaving the three `chat-*` values empty means the remote provider is skipped and only the local Ollama model answers (the code treats a provider without endpoint, model and key as not configured). Whether Aspire accepts empty parameter values is untested; if it prompts anyway, enter a placeholder for model and endpoint and leave the key empty.

To use a remote provider later, fill in the three values (Groq: `https://api.groq.com/openai/v1`; OpenRouter: `https://openrouter.ai/api/v1`) with a model and key from the provider's dashboard. Check the current free limits first.

## 3. Run

```bash
dotnet run --project src/AskYourBlog.AppHost
```

Open the Aspire dashboard (the URL is printed in the console). The first start pulls `pgvector/pgvector:pg17` and downloads both Ollama models, so it takes a while. Wait until `api` is Running.

Expected, not confirmed: the `DatabaseInitializer` creates the vector extension and the collection `blog_768d_v1` on start.

## 4. Ingest the posts

Ingestion is not automatic. Take the API port from the dashboard:

```bash
curl -X POST http://localhost:<api-port>/api/v1/ingest -H "X-Admin-Key: <your admin key>"
```

It returns an ingestion report (posts read, chunks created, skipped). Run it twice: the second run should change nothing (incremental, idempotent).

## 5. Ask by hand

```bash
curl -X POST http://localhost:<api-port>/api/v1/ask \
  -H "Content-Type: application/json" \
  -d '{"question":"How do I use Directory.Packages.props in NuGet?"}'

curl -X POST http://localhost:<api-port>/api/v1/search \
  -H "Content-Type: application/json" \
  -d '{"question":"How do I use Directory.Packages.props in NuGet?"}'
```

`/ask` returns the answer with citations. `/search` returns only the retrieved chunks with their scores, which is what we use to calibrate `Rag:MinScore`.
Also try a question the blog does not cover: the expected behaviour is an "I don't know" answer, not an invented one.

## 6. What to report back

- Did `dotnet build` and `dotnet test` pass?
- Did Aspire start every resource? Which one failed and with what log line?
- The ingestion report (numbers) and the time it took.
- Three real questions, the answers, and how long each took.
- Anything surprising in the scores returned by `/search`.

## Evaluation

After this works, review `golden/golden.v1.jsonl` and run the evaluation runner (see the README).
