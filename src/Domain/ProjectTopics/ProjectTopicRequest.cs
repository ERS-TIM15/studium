using Domain.Common;

namespace Domain.ProjectTopics;

/// <summary>
/// Zahtev studentskog tima za izradu projektne teme (ST-022).
/// Stanje se menja isključivo kroz domenske operacije; sva svojstva imaju privatan seter.
/// Novi zahtev nastaje uvek u stanju <see cref="ProjectTopicRequestStatus.Pending"/> ("Na čekanju").
/// </summary>
public sealed class ProjectTopicRequest
{
    private ProjectTopicRequest()
    {
    }

    public Guid Id { get; private set; }

    public Guid TeamId { get; private set; }

    public Guid ProjectTopicId { get; private set; }

    public Guid RequestedByStudentId { get; private set; }

    public ProjectTopicRequestStatus Status { get; private set; }

    public DateTimeOffset SubmittedAtUtc { get; private set; }

    public Guid? ReviewedByTeacherId { get; private set; }

    public DateTimeOffset? ReviewedAtUtc { get; private set; }

    public string? RejectionReason { get; private set; }

    /// <summary>
    /// Verzija zapisa za optimističko zaključavanje u adapterima.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Nezavisna kopija zahteva za potrebe memorijskih adaptera.
    /// </summary>
    public ProjectTopicRequest Copy() => new()
    {
        Id = Id,
        TeamId = TeamId,
        ProjectTopicId = ProjectTopicId,
        RequestedByStudentId = RequestedByStudentId,
        Status = Status,
        SubmittedAtUtc = SubmittedAtUtc,
        ReviewedByTeacherId = ReviewedByTeacherId,
        ReviewedAtUtc = ReviewedAtUtc,
        RejectionReason = RejectionReason,
        Version = Version
    };

    /// <summary>
    /// Postavlja verziju pri upisu u skladište; poziva je isključivo adapter.
    /// </summary>
    public void MarkStored(int version) => Version = version;

    public Result Approve(Guid teacherId, DateTimeOffset reviewedAtUtc) =>
        TryReview(teacherId, reviewedAtUtc, ProjectTopicRequestStatus.Approved, reason: null);

    public Result Reject(Guid teacherId, DateTimeOffset reviewedAtUtc, string? reason = null) =>
        TryReview(teacherId, reviewedAtUtc, ProjectTopicRequestStatus.Rejected, reason);

    private Result TryReview(
        Guid teacherId,
        DateTimeOffset reviewedAtUtc,
        ProjectTopicRequestStatus nextStatus,
        string? reason)
    {
        if (teacherId == Guid.Empty)
        {
            return Result.Failure("Identifikator nastavnika mora biti zadat.");
        }

        if (Status != ProjectTopicRequestStatus.Pending)
        {
            return Result.Failure("Odluka je već doneta ili zahtev više nije na čekanju.");
        }

        Status = nextStatus;
        ReviewedByTeacherId = teacherId;
        ReviewedAtUtc = reviewedAtUtc.ToUniversalTime();
        RejectionReason = nextStatus == ProjectTopicRequestStatus.Rejected && !string.IsNullOrWhiteSpace(reason)
            ? reason.Trim()
            : null;

        return Result.Success();
    }

    /// <summary>
    /// Kreira novi zahtev u početnom stanju <see cref="ProjectTopicRequestStatus.Pending"/> ("Na čekanju").
    /// </summary>
    public static ProjectTopicRequestCreation TryCreate(
        Guid teamId,
        Guid projectTopicId,
        Guid requestedByStudentId,
        DateTimeOffset submittedAtUtc,
        Guid? requestId = null) =>
        CreateValidated(
            requestId ?? Guid.NewGuid(),
            teamId,
            projectTopicId,
            requestedByStudentId,
            ProjectTopicRequestStatus.Pending,
            submittedAtUtc);

    /// <summary>
    /// Rekonstruiše postojeći zapis zahteva sa sačuvanim stanjem (bez prelaza stanja,
    /// koji pripadaju posebnim slučajevima upotrebe drugih članova tima).
    /// </summary>
    public static ProjectTopicRequestCreation Restore(
        Guid id,
        Guid teamId,
        Guid projectTopicId,
        Guid requestedByStudentId,
        ProjectTopicRequestStatus status,
        DateTimeOffset submittedAtUtc) =>
        CreateValidated(
            id,
            teamId,
            projectTopicId,
            requestedByStudentId,
            status,
            submittedAtUtc);

    private static ProjectTopicRequestCreation CreateValidated(
        Guid id,
        Guid teamId,
        Guid projectTopicId,
        Guid requestedByStudentId,
        ProjectTopicRequestStatus status,
        DateTimeOffset submittedAtUtc)
    {
        if (id == Guid.Empty)
        {
            return ProjectTopicRequestCreation.Failure("Identifikator zahteva ne može biti prazan.");
        }

        if (teamId == Guid.Empty)
        {
            return ProjectTopicRequestCreation.Failure("Identifikator tima mora biti zadat.");
        }

        if (projectTopicId == Guid.Empty)
        {
            return ProjectTopicRequestCreation.Failure("Identifikator projektne teme mora biti zadat.");
        }

        if (requestedByStudentId == Guid.Empty)
        {
            return ProjectTopicRequestCreation.Failure("Identifikator predstavnika tima mora biti zadat.");
        }

        if (!Enum.IsDefined(status))
        {
            return ProjectTopicRequestCreation.Failure("Status zahteva nije ispravan.");
        }

        return ProjectTopicRequestCreation.Success(new ProjectTopicRequest
        {
            Id = id,
            TeamId = teamId,
            ProjectTopicId = projectTopicId,
            RequestedByStudentId = requestedByStudentId,
            Status = status,
            SubmittedAtUtc = submittedAtUtc.ToUniversalTime()
        });
    }
}
