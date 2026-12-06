using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Domain.TeamActivities;

namespace Application.TeamActivities;

public interface ITopicRequestRepository
{
    Task<TopicRequest?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken = default);
    Task UpdateAsync(TopicRequest request, CancellationToken cancellationToken = default);
}
