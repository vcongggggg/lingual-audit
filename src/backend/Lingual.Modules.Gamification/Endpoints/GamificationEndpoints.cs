using System.Security.Claims;
using Lingual.Infrastructure.Endpoint;
using Lingual.Modules.Gamification.Contracts;
using Lingual.Modules.Gamification.Contracts.DTOs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Lingual.Modules.Gamification.Endpoints;

public class GamificationEndpoints : IEndpointBase
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/gamification")
            .WithTags("Gamification");

        // User Profile & Achievements Summary API (F3: đã gỡ endpoint HTTP /xp/award, F4: khóa BOLA chỉ lấy từ JWT)
        group.MapGet("/profile/summary", async (
            HttpContext httpContext,
            [FromServices] IGamificationService gamificationService,
            CancellationToken ct) =>
        {
            var currentUserId = GetCurrentUserId(httpContext);
            if (!currentUserId.HasValue)
            {
                return Results.Unauthorized();
            }

            var result = await gamificationService.GetUserProfileSummaryAsync(currentUserId.Value, ct);
            return Results.Ok(result);
        })
        .WithName("GetUserProfileSummary")
        .WithSummary("Lấy thông tin tổng quan hồ sơ cá nhân và thành tích gamification")
        .WithDescription("Trả về cấp độ, điểm XP, chuỗi Streak, danh sách huy hiệu và chỉ số học tập.")
        .Produces<UserProfileSummaryDto>(StatusCodes.Status200OK)
        .RequireAuthorization();
    }

    private static Guid? GetCurrentUserId(HttpContext? context)
    {
        if (context == null) return null;
        var sub = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        return Guid.TryParse(sub, out var guid) ? guid : null;
    }
}
