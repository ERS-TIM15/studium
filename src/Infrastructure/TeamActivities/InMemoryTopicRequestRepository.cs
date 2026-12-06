using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using Application.TeamActivities;
using Domain.TeamActivities;

namespace Infrastructure.TeamActivities;

public sealed class InMemoryTopicRequestRepository : ITopicRequestRepository
{
    private readonly ConcurrentDictionary<Guid, TopicRequest> _requests = new();

    public Task<TopicRequest?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        _requests.TryGetValue(requestId, out var request);
        return Task.FromResult(request);
    }

    public Task UpdateAsync(TopicRequest request, CancellationToken cancellationToken = default)
    {
        _requests[request.Id] = request;
        return Task.CompletedTask;
    }
}
