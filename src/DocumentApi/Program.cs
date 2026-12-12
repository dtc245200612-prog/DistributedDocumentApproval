var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<DocumentStore>();
var app = builder.Build();
app.Services.GetRequiredService<DocumentStore>().Initialize();
app.MapGet("/health", () => Results.Ok(new { service = "Document API", status = "OK" }));
app.MapPost("/documents", (CreateDocument input, DocumentStore store) =>
{
    if (string.IsNullOrWhiteSpace(input.Title) || string.IsNullOrWhiteSpace(input.Creator) || string.IsNullOrWhiteSpace(input.Approver))
        return Results.BadRequest(new { error = "Cần nhập tiêu đề, người tạo và người phê duyệt." });
    var doc = store.Create(input);
    return Results.Created($"/documents/{doc.Id}", doc);
});
app.MapGet("/documents", (DocumentStore store) => Results.Ok(store.List()));
app.MapGet("/documents/{id}", (string id, DocumentStore store) => store.Get(id) is {} doc ? Results.Ok(doc) : Results.NotFound());
foreach (var action in new[] { "submit", "approve", "reject" })
{
    var currentAction = action;
    app.MapPost($"/documents/{{id}}/{currentAction}", (string id, ProcessDocument input, DocumentStore store) =>
    {
        var result = store.Transition(id, currentAction, input);
        return result.Code == 200 ? Results.Ok(result.Doc) : Results.Json(new { error = result.Error }, statusCode: result.Code);
    });
}
app.Run();
