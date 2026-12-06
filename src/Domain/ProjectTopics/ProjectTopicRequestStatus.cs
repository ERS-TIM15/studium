namespace Domain.ProjectTopics;

/// <summary>
/// Stanja zahteva tima za izradu projektne teme (ST-022):
/// <see cref="Pending"/> ("Na čekanju"), <see cref="Approved"/> ("Odobren"),
/// <see cref="Rejected"/> ("Odbijen") i <see cref="Withdrawn"/> ("Povučen").
/// </summary>
public enum ProjectTopicRequestStatus
{
    Pending,
    Approved,
    Rejected,
    Withdrawn
}
