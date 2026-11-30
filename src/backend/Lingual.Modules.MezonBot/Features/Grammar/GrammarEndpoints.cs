using Lingual.Infrastructure.Endpoint;
using Lingual.Modules.MezonBot.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Lingual.Modules.MezonBot.Features.Grammar;

public sealed class GrammarEndpoints : IEndpointBase
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/grammar").WithTags("Grammar");
        group.MapGet("/topics", async ([FromServices] GrammarPracticeService grammar, [FromQuery] string? level, CancellationToken ct) =>
            Results.Ok(await grammar.GetCatalogAsync(level, ct))).AllowAnonymous();
        group.MapGet("/lessons/{slug}", async ([FromServices] GrammarPracticeService grammar, string slug, CancellationToken ct) =>
        {
            var lesson = await grammar.GetLessonAsync(slug, ct);
            return lesson is null ? Results.NotFound() : Results.Ok(lesson);
        }).AllowAnonymous();
        group.MapPost("/lessons/{slug}/answers", async ([FromServices] GrammarPracticeService grammar, string slug, GrammarAnswerRequest request, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.QuestionId) || string.IsNullOrWhiteSpace(request.Answer))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["answer"] = ["Question and answer are required."] });
            var result = await grammar.CheckAnswerAsync(slug, request.QuestionId, request.Answer, ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).AllowAnonymous();
    }
}
