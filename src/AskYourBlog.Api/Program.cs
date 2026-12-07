using AskYourBlog.Api.Composition;
using AskYourBlog.Api.Endpoints;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddRag(builder.Configuration);
builder.Services.AddOpenApi();

var app = builder.Build();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    // Document at /openapi/v1.json, interactive page at /scalar/v1.
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapAsk();
app.MapSearch();
app.MapIngest(app.Configuration);

app.Run();