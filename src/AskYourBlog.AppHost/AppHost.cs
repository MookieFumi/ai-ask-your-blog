using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// Read the AppHost user secrets here, before the optional parameters are checked. The check below runs while
// the builder is being composed, and it must not depend on when or whether the builder loads user secrets.
builder.Configuration.AddUserSecrets(typeof(Program).Assembly, optional: true);

// pgvector image: tag pg17 verified on Docker Hub (2026-11-02).
// The password is an explicit parameter. Without it Aspire generates one per resource name and keeps it
// in user secrets, so renaming the resource leaves the persistent volume with a password nobody knows.
var postgresPassword = builder.AddParameter("postgres-password", secret: true);
var postgres = builder.AddPostgres("postgres", password: postgresPassword)
    .WithImage("pgvector/pgvector")
    .WithImageTag("pg17")
    .WithDataVolume("askyourblog-pgdata");
var blogDb = postgres.AddDatabase("blog-db");

var api = builder.AddProject<Projects.AskYourBlog_Api>("api")
    .WithReference(blogDb)
    .WaitFor(blogDb)
    .WithEnvironment("Blog__PostsDir", builder.AddParameter("posts-dir"))
    .WithEnvironment("Admin__Key", builder.AddParameter("admin-key", secret: true))
    .WithUrlForEndpoint("http", _ => new ResourceUrlAnnotation { Url = "/scalar/v1", DisplayText = "Scalar" });

// Remote chat provider (Groq or OpenRouter) is optional: it is wired only when endpoint, model and key
// are all set (user secrets "Parameters:chat-*"). Without them only the local Ollama model answers.
// Base URLs verified in the official docs (2026-11-02): https://api.groq.com/openai/v1 and https://openrouter.ai/api/v1
var missingChatParameters = new[] { "chat-endpoint", "chat-model", "chat-api-key" }
    .Where(name => string.IsNullOrWhiteSpace(builder.Configuration[$"Parameters:{name}"]))
    .ToList();
var hasRemoteChat = missingChatParameters.Count == 0;
// Names only, never values.
Console.WriteLine($"AppHost parameters found in configuration: {string.Join(", ", builder.Configuration.GetSection("Parameters").GetChildren().Select(c => c.Key))}.");
Console.WriteLine(hasRemoteChat
    ? "Remote chat provider: enabled."
    : $"Remote chat provider: disabled, no value for {string.Join(", ", missingChatParameters)}. Only local Ollama will answer.");
if (hasRemoteChat)
{
    // Shown in the dashboard as an external dependency. Informational only: no health check, so it never
    // spends quota or sends the key. The URL is the same chat-endpoint the API uses.
    if (Uri.TryCreate(builder.Configuration["Parameters:chat-endpoint"], UriKind.Absolute, out var chatUri))
    {
        var remoteChat = builder.AddExternalService("remote-chat", chatUri);
        api.WithReference(remoteChat);
    }

    api.WithEnvironment("Chat__Remote__Endpoint", builder.AddParameter("chat-endpoint"))
        .WithEnvironment("Chat__Remote__Model", builder.AddParameter("chat-model"))
        .WithEnvironment("Chat__Remote__ApiKey", builder.AddParameter("chat-api-key", secret: true));
}

if (builder.ExecutionContext.IsPublishMode)
{
    // Cloud: no Ollama (slow on CPU, expensive on GPU). Embeddings go to a remote provider.
    api.WithEnvironment("Embeddings__Remote__Endpoint", builder.AddParameter("embeddings-endpoint"))
        .WithEnvironment("Embeddings__Remote__Model", builder.AddParameter("embeddings-model"))
        .WithEnvironment("Embeddings__Remote__ApiKey", builder.AddParameter("embeddings-api-key", secret: true));
}
else
{
    // Local: Ollama with a persistent volume so models are not downloaded again.
    var ollama = builder.AddOllama("ollama").WithDataVolume();
    var chatModel = ollama.AddModel("local-chat-model", "llama3.2:3b");
    var embeddingModel = ollama.AddModel("local-embedding-model", "nomic-embed-text");
    api.WithReference(chatModel).WaitFor(chatModel)
        .WithReference(embeddingModel).WaitFor(embeddingModel);
}

builder.Build().Run();