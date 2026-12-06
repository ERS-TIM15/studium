using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Application.TeamActivities;
using Domain.TeamActivities;
using Infrastructure.TeamActivities;
using NUnit.Framework;

namespace Tests.Domain;

public sealed class RejectTopicRequestTests
{
    // Testiranje uspešnog odbijanja zahteva na čekanju uz validno obrazloženje
    [Test]
    public async Task HandleAsync_PendingRequestWithValidExplanation_RejectsAndSavesReason()
    {
        var repository = new InMemoryTopicRequestRepository();
        var requestId = Guid.NewGuid();
        var request = new TopicRequest(requestId, Guid.NewGuid(), Guid.NewGuid(), TopicRequestStatus.Pending);
        await repository.UpdateAsync(request);

        var handler = new RejectTopicRequestHandler(repository);
        var result = await handler.HandleAsync(
            new RejectTopicRequestCommand(requestId, "  Tema je već popunjena.  "));

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.RejectionReason, Is.EqualTo("Tema je već popunjena."));
        Assert.That(request.Status, Is.EqualTo(TopicRequestStatus.Rejected));
    }

    // Testiranje da se odbijanje odbija kada obrazloženje nedostaje ili je prazno
    [Test]
    public void Reject_EmptyOrWhitespaceExplanation_ReturnsFailureWithoutChangingStatus()
    {
        var request = new TopicRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TopicRequestStatus.Pending);

        var outcome = request.Reject("   ");

        Assert.That(outcome.IsSuccess, Is.False);
        Assert.That(request.Status, Is.EqualTo(TopicRequestStatus.Pending));
        Assert.That(request.RejectionReason, Is.Null);
    }

    // Testiranje da se zahtev koji nije na čekanju (npr. već odobren) ne može odbiti
    [Test]
    public void Reject_AlreadyApprovedRequest_ReturnsFailure()
    {
        var request = new TopicRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TopicRequestStatus.Approved);

        var outcome = request.Reject("Nema dovoljno kapaciteta.");

        Assert.That(outcome.IsSuccess, Is.False);
        Assert.That(request.Status, Is.EqualTo(TopicRequestStatus.Approved));
    }

    // Testiranje slučaja kada traženi zahtev ne postoji u repozitorijumu
    [Test]
    public async Task HandleAsync_NonExistentRequest_ReturnsFailure()
    {
        var repository = new InMemoryTopicRequestRepository();
        var handler = new RejectTopicRequestHandler(repository);

        var result = await handler.HandleAsync(
            new RejectTopicRequestCommand(Guid.NewGuid(), "Nedovoljno detaljan opis."));

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
    }
}
