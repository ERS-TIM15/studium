using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.TeamActivities;

public enum TopicRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Withdrawn = 3
}

public sealed record RejectTopicRequestOutcome(bool IsSuccess, string? Error)
{
    public static RejectTopicRequestOutcome Success() => new(true, null);

    public static RejectTopicRequestOutcome Failure(string error) => new(false, error);
}

public sealed class TopicRequest
{
    public TopicRequest(
        Guid id,
        Guid topicId,
        Guid teamId,
        TopicRequestStatus status = TopicRequestStatus.Pending,
        string? rejectionReason = null)
    {
        Id = id;
        TopicId = topicId;
        TeamId = teamId;
        Status = status;
        RejectionReason = rejectionReason;
    }

    public Guid Id { get; }

    public Guid TopicId { get; }

    public Guid TeamId { get; }

    public TopicRequestStatus Status { get; private set; }

    public string? RejectionReason { get; private set; }

    public RejectTopicRequestOutcome Reject(string? explanation)
    {
        if (Status != TopicRequestStatus.Pending)
        {
            return RejectTopicRequestOutcome.Failure("Samo zahtev koji je na čekanju može biti odbijen.\n");
        }

        if (string.IsNullOrWhiteSpace(explanation))
        {
            return RejectTopicRequestOutcome.Failure("U slučaju odbijanja, obavezno je navesti obrazloženje.");
        }

        Status = TopicRequestStatus.Rejected;
        RejectionReason = explanation.Trim();
        return RejectTopicRequestOutcome.Success();
    }
}
