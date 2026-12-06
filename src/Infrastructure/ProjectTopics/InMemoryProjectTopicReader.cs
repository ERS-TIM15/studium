using System.Collections.Concurrent;
using Application.ProjectTopics;

namespace Infrastructure.ProjectTopics;

/// <summary>
/// Memorijski adapter za čitanje projektnih tema dok se ne poveže modul za njihovo
/// kreiranje (ST-022).
/// </summary>
public sealed class InMemoryProjectTopicReader : IProjectTopicReader
{
    private readonly ConcurrentDictionary<Guid, ProjectTopicSummary> _topics;

    public InMemoryProjectTopicReader(IEnumerable<ProjectTopicSummary>? topics = null)
    {
        _topics = topics is null
            ? new ConcurrentDictionary<Guid, ProjectTopicSummary>()
            : new ConcurrentDictionary<Guid, ProjectTopicSummary>(
                topics.Select(topic => new KeyValuePair<Guid, ProjectTopicSummary>(topic.Id, topic)));
    }

    public Task<ProjectTopicSummary?> GetByIdAsync(
        Guid topicId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _topics.TryGetValue(topicId, out var topic);
        return Task.FromResult(topic);
    }
}
