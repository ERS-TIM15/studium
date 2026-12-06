namespace Application.ProjectTopics;

/// <summary>
/// Port za čitanje projektne teme koju kreira drugi modul/član tima (ST-022).
/// Kada modul za kreiranje tema bude integrisan, dovoljno je registrovati adapter
/// nad njegovim skladištem bez izmene slučaja upotrebe podnošenja zahteva.
/// </summary>
public interface IProjectTopicReader
{
    Task<ProjectTopicSummary?> GetByIdAsync(
        Guid topicId,
        CancellationToken cancellationToken = default);
}
