namespace Application.ProjectTopics;

/// <summary>
/// Minimalni podaci o projektnoj temi potrebni za proveru postojanja i pripadnosti
/// projektnoj aktivnosti prilikom podnošenja zahteva (ST-022).
/// </summary>
public sealed record ProjectTopicSummary(
    Guid Id,
    Guid ProjectActivityId);
