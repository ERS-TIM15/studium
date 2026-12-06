using Application.Teams;
using Domain.ProjectTopics;

namespace Application.ProjectTopics;

/// <summary>
/// ST-022 (izbor projektne teme): predstavnik tima podnosi zahtev za izradu projektne teme
/// u okviru projektne aktivnosti kojoj tim pripada.
/// Zahtev se kreira u stanju <see cref="ProjectTopicRequestStatus.Pending"/> ("Na čekanju").
/// Prihvatanje, odbijanje, povlačenje i praćenje slobodnih mesta na temi pripadaju
/// posebnim slučajevima upotrebe drugih članova tima.
/// </summary>
public sealed class SubmitProjectTopicRequestHandler
{
    private readonly ITeamRepository _teamRepository;
    private readonly IProjectTopicReader _topicReader;
    private readonly IProjectTopicRequestRepository _requestRepository;
    private readonly TimeProvider _timeProvider;

    public SubmitProjectTopicRequestHandler(
        ITeamRepository teamRepository,
        IProjectTopicReader topicReader,
        IProjectTopicRequestRepository requestRepository,
        TimeProvider timeProvider)
    {
        _teamRepository = teamRepository;
        _topicReader = topicReader;
        _requestRepository = requestRepository;
        _timeProvider = timeProvider;
    }

    public async Task<SubmitProjectTopicRequestResult> HandleAsync(
        SubmitProjectTopicRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return SubmitProjectTopicRequestResult.Canceled();
        }

        if (command.RequestingStudentId == Guid.Empty)
        {
            return SubmitProjectTopicRequestResult.Forbidden();
        }

        if (command.TeamId == Guid.Empty)
        {
            return SubmitProjectTopicRequestResult.InvalidRequest("Identifikator tima je obavezan.");
        }

        if (command.ProjectTopicId == Guid.Empty)
        {
            return SubmitProjectTopicRequestResult.InvalidRequest("Identifikator projektne teme je obavezan.");
        }

        Studium.Domain.Entities.StudentTeam? team;
        try
        {
            team = await _teamRepository.GetByIdAsync(command.TeamId, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return SubmitProjectTopicRequestResult.Canceled();
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return SubmitProjectTopicRequestResult.Canceled();
        }

        if (team is null)
        {
            return SubmitProjectTopicRequestResult.TeamNotFound();
        }

        if (!team.IsRepresentative(command.RequestingStudentId))
        {
            return SubmitProjectTopicRequestResult.Forbidden();
        }

        ProjectTopicSummary? topic;
        try
        {
            topic = await _topicReader.GetByIdAsync(command.ProjectTopicId, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return SubmitProjectTopicRequestResult.Canceled();
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return SubmitProjectTopicRequestResult.Canceled();
        }

        if (topic is null)
        {
            return SubmitProjectTopicRequestResult.TopicNotFound();
        }

        if (topic.ProjectActivityId != team.ProjectActivityId)
        {
            return SubmitProjectTopicRequestResult.TopicActivityMismatch();
        }

        IReadOnlyList<ProjectTopicRequest> existingRequests;
        try
        {
            existingRequests = await _requestRepository.GetByTeamIdAsync(team.Id, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return SubmitProjectTopicRequestResult.Canceled();
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return SubmitProjectTopicRequestResult.Canceled();
        }

        if (existingRequests.Any(request => request.Status == ProjectTopicRequestStatus.Approved))
        {
            return SubmitProjectTopicRequestResult.TeamAlreadyHasApprovedTopic();
        }

        if (existingRequests.Any(request =>
                request.ProjectTopicId == topic.Id &&
                request.Status == ProjectTopicRequestStatus.Pending))
        {
            return SubmitProjectTopicRequestResult.DuplicatePendingRequest();
        }

        var creation = ProjectTopicRequest.TryCreate(
            team.Id,
            topic.Id,
            command.RequestingStudentId,
            _timeProvider.GetUtcNow());

        if (!creation.IsSuccess)
        {
            return SubmitProjectTopicRequestResult.InvalidRequest(
                creation.Error ?? "Nevažeći podaci zahteva za projektnu temu.");
        }

        ProjectTopicRequestAddResult outcome;
        try
        {
            outcome = await _requestRepository.AddAsync(creation.Request!, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return SubmitProjectTopicRequestResult.Canceled();
        }

        return outcome.Status switch
        {
            ProjectTopicRequestAddStatus.Added =>
                SubmitProjectTopicRequestResult.Submitted(ProjectTopicRequestItem.From(creation.Request!)),
            ProjectTopicRequestAddStatus.TeamAlreadyHasApprovedTopic =>
                SubmitProjectTopicRequestResult.TeamAlreadyHasApprovedTopic(),
            ProjectTopicRequestAddStatus.DuplicatePendingRequest =>
                SubmitProjectTopicRequestResult.DuplicatePendingRequest(),
            ProjectTopicRequestAddStatus.DuplicateId =>
                SubmitProjectTopicRequestResult.InvalidRequest("Zahtev sa istim identifikatorom već postoji."),
            ProjectTopicRequestAddStatus.Canceled =>
                SubmitProjectTopicRequestResult.Canceled(),
            _ => SubmitProjectTopicRequestResult.InvalidRequest("Zahtev nije ispravan.")
        };
    }
}
