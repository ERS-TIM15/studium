using Domain.ProjectTopics;
using NUnit.Framework;

namespace Tests.Domain;

[TestFixture]
public sealed class ProjectTopicRequestTests
{
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid TopicId = Guid.NewGuid();
    private static readonly Guid RepresentativeId = Guid.NewGuid();
    private static readonly DateTimeOffset SubmittedAt = new(2026, 12, 6, 15, 0, 0, TimeSpan.FromHours(1));

    [Test]
    public void TryCreate_AssignsPropertiesAndStartsPending()
    {
        var creation = ProjectTopicRequest.TryCreate(TeamId, TopicId, RepresentativeId, SubmittedAt);

        Assert.That(creation.IsSuccess, Is.True);
        var request = creation.Request!;
        Assert.Multiple(() =>
        {
            Assert.That(request.Id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(request.TeamId, Is.EqualTo(TeamId));
            Assert.That(request.ProjectTopicId, Is.EqualTo(TopicId));
            Assert.That(request.RequestedByStudentId, Is.EqualTo(RepresentativeId));
            Assert.That(request.Status, Is.EqualTo(ProjectTopicRequestStatus.Pending));
            Assert.That(request.SubmittedAtUtc, Is.EqualTo(SubmittedAt.ToUniversalTime()));
            Assert.That(request.SubmittedAtUtc.Offset, Is.EqualTo(TimeSpan.Zero));
        });
    }

    [Test]
    public void TryCreate_UsesProvidedRequestId()
    {
        var requestId = Guid.NewGuid();

        var creation = ProjectTopicRequest.TryCreate(TeamId, TopicId, RepresentativeId, SubmittedAt, requestId);

        Assert.That(creation.IsSuccess, Is.True);
        Assert.That(creation.Request!.Id, Is.EqualTo(requestId));
    }

    [Test]
    public void TryCreate_RejectsEmptyTeamId()
    {
        var creation = ProjectTopicRequest.TryCreate(Guid.Empty, TopicId, RepresentativeId, SubmittedAt);

        AssertFailure(creation);
    }

    [Test]
    public void TryCreate_RejectsEmptyTopicId()
    {
        var creation = ProjectTopicRequest.TryCreate(TeamId, Guid.Empty, RepresentativeId, SubmittedAt);

        AssertFailure(creation);
    }

    [Test]
    public void TryCreate_RejectsEmptyRequesterId()
    {
        var creation = ProjectTopicRequest.TryCreate(TeamId, TopicId, Guid.Empty, SubmittedAt);

        AssertFailure(creation);
    }

    [Test]
    public void TryCreate_RejectsEmptyExplicitRequestId()
    {
        var creation = ProjectTopicRequest.TryCreate(TeamId, TopicId, RepresentativeId, SubmittedAt, Guid.Empty);

        AssertFailure(creation);
    }

    [TestCase(ProjectTopicRequestStatus.Pending)]
    [TestCase(ProjectTopicRequestStatus.Approved)]
    [TestCase(ProjectTopicRequestStatus.Rejected)]
    [TestCase(ProjectTopicRequestStatus.Withdrawn)]
    public void Restore_SupportsAllDefinedStatuses(ProjectTopicRequestStatus status)
    {
        var id = Guid.NewGuid();

        var creation = ProjectTopicRequest.Restore(id, TeamId, TopicId, RepresentativeId, status, SubmittedAt);

        Assert.That(creation.IsSuccess, Is.True);
        Assert.That(creation.Request!.Status, Is.EqualTo(status));
    }

    [Test]
    public void Restore_RejectsUndefinedStatus()
    {
        var creation = ProjectTopicRequest.Restore(
            Guid.NewGuid(),
            TeamId,
            TopicId,
            RepresentativeId,
            (ProjectTopicRequestStatus)99,
            SubmittedAt);

        AssertFailure(creation);
    }

    [Test]
    public void Copy_ProducesIndependentSnapshotWithSameState()
    {
        var original = ProjectTopicRequest.Restore(
            Guid.NewGuid(),
            TeamId,
            TopicId,
            RepresentativeId,
            ProjectTopicRequestStatus.Approved,
            SubmittedAt).Request!;

        var copy = original.Copy();

        Assert.Multiple(() =>
        {
            Assert.That(copy, Is.Not.SameAs(original));
            Assert.That(copy.Id, Is.EqualTo(original.Id));
            Assert.That(copy.TeamId, Is.EqualTo(original.TeamId));
            Assert.That(copy.ProjectTopicId, Is.EqualTo(original.ProjectTopicId));
            Assert.That(copy.RequestedByStudentId, Is.EqualTo(original.RequestedByStudentId));
            Assert.That(copy.Status, Is.EqualTo(original.Status));
            Assert.That(copy.SubmittedAtUtc, Is.EqualTo(original.SubmittedAtUtc));
        });
    }

    [Test]
    public void ProjectTopicRequest_ExposesNoPublicSetters()
    {
        var writable = typeof(ProjectTopicRequest)
            .GetProperties()
            .Where(property => property.SetMethod is { IsPublic: true })
            .Select(property => property.Name)
            .ToArray();

        Assert.That(writable, Is.Empty);
    }

    private static void AssertFailure(ProjectTopicRequestCreation creation)
    {
        Assert.Multiple(() =>
        {
            Assert.That(creation.IsSuccess, Is.False);
            Assert.That(creation.Request, Is.Null);
            Assert.That(creation.Error, Is.Not.Null.And.Not.Empty);
        });
    }
}
