var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<DocumentStore>();
var app = builder.Build();
app.Services.GetRequiredService<DocumentStore>().Initialize();
app.MapGet("/health", () => Results.Ok(new { service = "Document API", status = "OK" }));
app.Run();
