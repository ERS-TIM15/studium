using System.Collections.Concurrent;
using Application.ProjectThemes;
using Studium.Domain.Entities;

namespace Infrastructure.ProjectThemes;

public sealed class InMemoryProjectThemeRequestRepository :
    IProjectThemeRequestRepository
{
    private readonly ConcurrentDictionary<Guid, ProjectThemeRequest> _requests;

    public InMemoryProjectThemeRequestRepository(
        IEnumerable<ProjectThemeRequest> requests)
    {
        _requests = new ConcurrentDictionary<Guid, ProjectThemeRequest>(
            requests.Select(request =>
                new KeyValuePair<Guid, ProjectThemeRequest>(request.Id, request.Copy())));
    }

    public Task<ProjectThemeRequest?> GetByIdAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(
            _requests.TryGetValue(requestId, out var request)
                ? request.Copy()
                : null);
    }

    public Task<ProjectThemeRequestUpdateResult> UpdateAsync(
        ProjectThemeRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        while (true)
        {
            if (!_requests.TryGetValue(request.Id, out var current))
            {
                return Task.FromResult(ProjectThemeRequestUpdateResult.RequestNotFound());
            }

            if (current.Version != request.Version)
            {
                return Task.FromResult(ProjectThemeRequestUpdateResult.Conflict());
            }

            var snapshot = request.Copy();
            snapshot.MarkStored(current.Version + 1);

            if (_requests.TryUpdate(request.Id, snapshot, current))
            {
                return Task.FromResult(ProjectThemeRequestUpdateResult.Updated());
            }
        }
    }
}
