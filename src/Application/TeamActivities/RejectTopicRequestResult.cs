using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Domain.TeamActivities;

namespace Application.TeamActivities;

public sealed record RejectTopicRequestResult(
    bool IsSuccess,
    string? Error,
    Guid? RequestId,
    string? RejectionReason)
{
    public static RejectTopicRequestResult Success(TopicRequest request) =>
        new(true, null, request.Id, request.RejectionReason);

    public static RejectTopicRequestResult Failure(string error) =>
        new(false, error, null, null);
}
