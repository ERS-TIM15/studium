using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Domain.TeamActivities;

namespace Application.TeamActivities;

public sealed class RejectTopicRequestHandler
{
    private readonly ITopicRequestRepository _repository;

    public RejectTopicRequestHandler(ITopicRequestRepository repository)
    {
        _repository = repository;
    }

    public async Task<RejectTopicRequestResult> HandleAsync(
        RejectTopicRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.RequestId == Guid.Empty)
        {
            return RejectTopicRequestResult.Failure("Unesiti ID je obavezan");
        }

        var request = await _repository.GetByIdAsync(command.RequestId, cancellationToken);
        if (request is null)
        {
            return RejectTopicRequestResult.Failure("Zahtev nije pronadeno");
        }

        var outcome = request.Reject(command.Explanation);
        if (!outcome.IsSuccess)
        {
            return RejectTopicRequestResult.Failure(outcome.Error ?? "Uspešno odbijanje");
        }

        await _repository.UpdateAsync(request, cancellationToken);
        return RejectTopicRequestResult.Success(request);
    }
}
