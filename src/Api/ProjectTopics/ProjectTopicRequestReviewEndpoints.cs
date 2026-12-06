using System.Security.Claims;
using System.Text.Json;
using Api.Home;
using Api.Identity;
using Application.ProjectTopics;

namespace Api.ProjectTopics;

/// <summary>
/// HTTP endpointi nastavnika za prihvatanje i odbijanje zahteva timova za projektnu temu (ST-022).
/// Identitet nastavnika dolazi isključivo iz sesije (US-7.5).
/// </summary>
public static class ProjectTopicRequestReviewEndpoints
{
    public static IEndpointRouteBuilder MapProjectTopicRequestReviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(
                "/topic-requests/{requestId:guid}/approve",
                ApproveAsync)
            .RequireAuthorization(HomeEndpoints.SessionOnlyPolicy);

        app.MapPost(
                "/topic-requests/{requestId:guid}/reject",
                RejectAsync)
            .RequireAuthorization(HomeEndpoints.SessionOnlyPolicy);

        return app;
    }

    private static Task<IResult> ApproveAsync(
        Guid requestId,
        ClaimsPrincipal user,
        ReviewProjectTopicRequestHandler handler,
        CancellationToken cancellationToken) =>
        ReviewAsync(
            requestId,
            ProjectTopicRequestDecision.Approve,
            reason: null,
            user,
            handler,
            cancellationToken);

    private static async Task<IResult> RejectAsync(
        Guid requestId,
        HttpRequest httpRequest,
        ClaimsPrincipal user,
        ReviewProjectTopicRequestHandler handler,
        CancellationToken cancellationToken)
    {
        var (isValidBody, reason) = await TryReadRejectReasonAsync(httpRequest, cancellationToken);
        if (!isValidBody)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["reason"] = new[] { "Telo zahteva mora biti ispravan JSON." }
            });
        }

        return await ReviewAsync(
            requestId,
            ProjectTopicRequestDecision.Reject,
            reason,
            user,
            handler,
            cancellationToken);
    }

    private static async Task<(bool IsValid, string? Reason)> TryReadRejectReasonAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ContentLength is 0 || !request.HasJsonContentType())
        {
            return (true, null);
        }

        try
        {
            var payload = await request.ReadFromJsonAsync<RejectProjectTopicRequestBody>(cancellationToken);
            return (true, payload?.Reason);
        }
        catch (JsonException)
        {
            return (false, null);
        }
    }

    private static async Task<IResult> ReviewAsync(
        Guid requestId,
        ProjectTopicRequestDecision decision,
        string? reason,
        ClaimsPrincipal user,
        ReviewProjectTopicRequestHandler handler,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetSessionUserId(out var teacherId))
        {
            return Results.Problem(
                title: "Korisnik nije prijavljen",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await handler.HandleAsync(
            new ReviewProjectTopicRequestCommand(requestId, teacherId, decision, reason),
            cancellationToken);

        return result.Status switch
        {
            ReviewProjectTopicRequestStatus.Updated => Results.Ok(result.Request),
            ReviewProjectTopicRequestStatus.RequestNotFound => Results.Problem(
                title: "Zahtev tima nije pronađen",
                detail: result.Error,
                statusCode: StatusCodes.Status404NotFound),
            ReviewProjectTopicRequestStatus.TeamNotFound => Results.Problem(
                title: "Tim nije pronađen",
                detail: result.Error,
                statusCode: StatusCodes.Status404NotFound),
            ReviewProjectTopicRequestStatus.Forbidden => Results.Problem(
                title: "Nedovoljno ovlašćenje",
                detail: result.Error,
                statusCode: StatusCodes.Status403Forbidden),
            ReviewProjectTopicRequestStatus.InvalidRequest => Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["topicRequest"] = new[] { result.Error ?? "Nevažeći podaci zahteva." }
                }),
            ReviewProjectTopicRequestStatus.InvalidState or
            ReviewProjectTopicRequestStatus.TeamAlreadyHasApprovedTopic or
            ReviewProjectTopicRequestStatus.Conflict => Results.Problem(
                title: "Odluka nad zahtevom nije moguća",
                detail: result.Error,
                statusCode: StatusCodes.Status409Conflict),
            ReviewProjectTopicRequestStatus.Canceled => Results.StatusCode(StatusCodes.Status499ClientClosedRequest),
            _ => Results.Problem(statusCode: StatusCodes.Status500InternalServerError)
        };
    }
}

public sealed record RejectProjectTopicRequestBody(string? Reason = null);
