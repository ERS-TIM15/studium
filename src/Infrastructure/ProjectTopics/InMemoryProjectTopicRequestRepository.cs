using Application.ProjectTopics;
using Domain.ProjectTopics;

namespace Infrastructure.ProjectTopics;

/// <summary>
/// Memorijski adapter za zahteve projektnih tema (ST-022).
/// Čuva i vraća kopije entiteta i obezbeđuje atomičnost provere i upisa.
/// </summary>
public sealed class InMemoryProjectTopicRequestRepository : IProjectTopicRequestRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, ProjectTopicRequest> _requests = new();

    public InMemoryProjectTopicRequestRepository(IEnumerable<ProjectTopicRequest>? initialRequests = null)
    {
        if (initialRequests is null)
        {
            return;
        }

        foreach (var request in initialRequests)
        {
            _requests[request.Id] = request.Copy();
        }
    }

    public Task<IReadOnlyList<ProjectTopicRequest>> GetByTeamIdAsync(
        Guid teamId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            IReadOnlyList<ProjectTopicRequest> result = _requests.Values
                .Where(request => request.TeamId == teamId)
                .Select(request => request.Copy())
                .ToArray();

            return Task.FromResult(result);
        }
    }

    public Task<ProjectTopicRequestAddResult> AddAsync(
        ProjectTopicRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ProjectTopicRequestAddResult.Canceled());
        }

        if (request is null)
        {
            return Task.FromResult(ProjectTopicRequestAddResult.InvalidRequest());
        }

        lock (_gate)
        {
            if (_requests.ContainsKey(request.Id))
            {
                return Task.FromResult(ProjectTopicRequestAddResult.DuplicateId());
            }

            if (_requests.Values.Any(existing =>
                    existing.TeamId == request.TeamId &&
                    existing.Status == ProjectTopicRequestStatus.Approved))
            {
                return Task.FromResult(ProjectTopicRequestAddResult.TeamAlreadyHasApprovedTopic());
            }

            if (_requests.Values.Any(existing =>
                    existing.TeamId == request.TeamId &&
                    existing.ProjectTopicId == request.ProjectTopicId &&
                    existing.Status == ProjectTopicRequestStatus.Pending))
            {
                return Task.FromResult(ProjectTopicRequestAddResult.DuplicatePendingRequest());
            }

            _requests[request.Id] = request.Copy();
            return Task.FromResult(ProjectTopicRequestAddResult.Added());
        }
    }
}
