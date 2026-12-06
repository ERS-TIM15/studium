using Application.ProjectTopics;
using Domain.ProjectTopics;

namespace Infrastructure.ProjectTopics;

/// <summary>
/// Memorijski adapter za zahteve projektnih tema (ST-022).
/// Čuva i vraća kopije entiteta i obezbeđuje atomičnost provere i upisa.
/// </summary>
public sealed class InMemoryProjectTopicRequestRepository
    : IProjectTopicRequestRepository, IProjectTopicRequestReviewRepository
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

    public Task<ProjectTopicRequest?> GetByIdAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult<ProjectTopicRequest?>(null);
        }

        lock (_gate)
        {
            return Task.FromResult(
                _requests.TryGetValue(requestId, out var request)
                    ? request.Copy()
                    : null);
        }
    }

    public Task<ProjectTopicRequestUpdateResult> UpdateAsync(
        ProjectTopicRequest request,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ProjectTopicRequestUpdateResult.Canceled());
        }

        lock (_gate)
        {
            if (!_requests.TryGetValue(request.Id, out var current))
            {
                return Task.FromResult(ProjectTopicRequestUpdateResult.NotFound());
            }

            if (current.Version != request.Version)
            {
                return Task.FromResult(ProjectTopicRequestUpdateResult.Conflict());
            }

            if (request.Status == ProjectTopicRequestStatus.Approved &&
                _requests.Values.Any(existing =>
                    existing.Id != request.Id &&
                    existing.TeamId == request.TeamId &&
                    existing.Status == ProjectTopicRequestStatus.Approved))
            {
                return Task.FromResult(ProjectTopicRequestUpdateResult.TeamAlreadyHasApprovedTopic());
            }

            var snapshot = request.Copy();
            snapshot.MarkStored(current.Version + 1);
            _requests[request.Id] = snapshot;

            return Task.FromResult(ProjectTopicRequestUpdateResult.Updated());
        }
    }
}
