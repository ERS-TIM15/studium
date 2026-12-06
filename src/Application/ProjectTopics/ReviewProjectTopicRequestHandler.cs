using Application.Teams;
using Domain.ProjectTopics;

namespace Application.ProjectTopics;

/// <summary>
/// Slučaj upotrebe za prihvatanje ili odbijanje zahteva tima za projektnu temu (ST-022).
/// Radi nad zahtevima koje podnosi predstavnik tima preko <see cref="SubmitProjectTopicRequestHandler"/>.
/// </summary>
public sealed class ReviewProjectTopicRequestHandler
{
    private readonly IProjectTopicRequestReviewRepository _requestRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly IProjectTopicStaffChecker _staffChecker;
    private readonly TimeProvider _timeProvider;

    public ReviewProjectTopicRequestHandler(
        IProjectTopicRequestReviewRepository requestRepository,
        ITeamRepository teamRepository,
        IProjectTopicStaffChecker staffChecker,
        TimeProvider timeProvider)
    {
        _requestRepository = requestRepository;
        _teamRepository = teamRepository;
        _staffChecker = staffChecker;
        _timeProvider = timeProvider;
    }

    public async Task<ReviewProjectTopicRequestResult> HandleAsync(
        ReviewProjectTopicRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ReviewProjectTopicRequestResult.Canceled();
        }

        if (command.RequestId == Guid.Empty)
        {
            return ReviewProjectTopicRequestResult.InvalidRequest("Identifikator zahteva je obavezan.");
        }

        if (command.RequestingTeacherId == Guid.Empty)
        {
            return ReviewProjectTopicRequestResult.Forbidden();
        }

        ProjectTopicRequest? request;
        try
        {
            request = await _requestRepository.GetByIdAsync(command.RequestId, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return ReviewProjectTopicRequestResult.Canceled();
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return ReviewProjectTopicRequestResult.Canceled();
        }

        if (request is null)
        {
            return ReviewProjectTopicRequestResult.RequestNotFound();
        }

        Studium.Domain.Entities.StudentTeam? team;
        try
        {
            team = await _teamRepository.GetByIdAsync(request.TeamId, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return ReviewProjectTopicRequestResult.Canceled();
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return ReviewProjectTopicRequestResult.Canceled();
        }

        if (team is null)
        {
            return ReviewProjectTopicRequestResult.TeamNotFound();
        }

        bool isStaff;
        try
        {
            isStaff = await _staffChecker.IsStaffOnOfferingAsync(
                command.RequestingTeacherId,
                team.CourseOfferingId,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return ReviewProjectTopicRequestResult.Canceled();
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return ReviewProjectTopicRequestResult.Canceled();
        }

        if (!isStaff)
        {
            return ReviewProjectTopicRequestResult.Forbidden();
        }

        if (request.Status != ProjectTopicRequestStatus.Pending)
        {
            return ReviewProjectTopicRequestResult.InvalidState(
                "Odluka je već doneta ili zahtev više nije na čekanju.");
        }

        var reviewedAt = _timeProvider.GetUtcNow();
        var decisionOutcome = command.Decision switch
        {
            ProjectTopicRequestDecision.Approve => request.Approve(command.RequestingTeacherId, reviewedAt),
            ProjectTopicRequestDecision.Reject => request.Reject(
                command.RequestingTeacherId,
                reviewedAt,
                command.RejectionReason),
            _ => Domain.Common.Result.Failure("Nepoznata odluka za zahtev.")
        };

        if (decisionOutcome.IsFailure)
        {
            return ReviewProjectTopicRequestResult.InvalidRequest(decisionOutcome.Error);
        }

        ProjectTopicRequestUpdateResult update;
        try
        {
            update = await _requestRepository.UpdateAsync(request, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return ReviewProjectTopicRequestResult.Canceled();
        }

        return update.Status switch
        {
            ProjectTopicRequestUpdateStatus.Updated =>
                ReviewProjectTopicRequestResult.Updated(ReviewedProjectTopicRequestItem.From(request)),
            ProjectTopicRequestUpdateStatus.NotFound =>
                ReviewProjectTopicRequestResult.RequestNotFound(),
            ProjectTopicRequestUpdateStatus.TeamAlreadyHasApprovedTopic =>
                ReviewProjectTopicRequestResult.TeamAlreadyHasApprovedTopic(),
            ProjectTopicRequestUpdateStatus.Canceled =>
                ReviewProjectTopicRequestResult.Canceled(),
            _ => ReviewProjectTopicRequestResult.Conflict()
        };
    }
}
