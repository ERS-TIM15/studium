using Application.ProjectTopics;
using Domain.ProjectTopics;
using Infrastructure.ProjectTopics;
using NUnit.Framework;

namespace Tests.Infrastructure;

[TestFixture]
public sealed class InMemoryProjectTopicRequestRepositoryTests
{
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid OtherTeamId = Guid.NewGuid();
    private static readonly Guid TopicId = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 15, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task AddAsync_StoresSnapshotAndGetByTeamIdReturnsIndependentCopy()
    {
        var repository = new InMemoryProjectTopicRequestRepository();
        var request = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now).Request!;

        var addResult = await repository.AddAsync(request);
        var loaded = await repository.GetByTeamIdAsync(TeamId);

        Assert.Multiple(() =>
        {
            Assert.That(addResult.Status, Is.EqualTo(ProjectTopicRequestAddStatus.Added));
            Assert.That(loaded, Has.Count.EqualTo(1));
            Assert.That(loaded[0], Is.Not.SameAs(request));
            Assert.That(loaded[0].Id, Is.EqualTo(request.Id));
            Assert.That(loaded[0].Status, Is.EqualTo(ProjectTopicRequestStatus.Pending));
        });
    }

    [Test]
    public async Task AddAsync_RejectsDuplicatePendingRequestForSameTeamAndTopic()
    {
        var repository = new InMemoryProjectTopicRequestRepository();
        var first = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now).Request!;
        var second = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now.AddMinutes(1)).Request!;

        var firstResult = await repository.AddAsync(first);
        var secondResult = await repository.AddAsync(second);

        Assert.Multiple(() =>
        {
            Assert.That(firstResult.Status, Is.EqualTo(ProjectTopicRequestAddStatus.Added));
            Assert.That(secondResult.Status, Is.EqualTo(ProjectTopicRequestAddStatus.DuplicatePendingRequest));
        });
    }

    [Test]
    public async Task AddAsync_RejectsWhenTeamAlreadyHasApprovedTopic()
    {
        var approved = ProjectTopicRequest.Restore(
            Guid.NewGuid(),
            TeamId,
            Guid.NewGuid(),
            StudentId,
            ProjectTopicRequestStatus.Approved,
            Now).Request!;
        var repository = new InMemoryProjectTopicRequestRepository(new[] { approved });
        var next = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now.AddHours(1)).Request!;

        var result = await repository.AddAsync(next);

        Assert.That(result.Status, Is.EqualTo(ProjectTopicRequestAddStatus.TeamAlreadyHasApprovedTopic));
    }

    [TestCase(ProjectTopicRequestStatus.Rejected)]
    [TestCase(ProjectTopicRequestStatus.Withdrawn)]
    public async Task AddAsync_AllowsNewRequestAfterRejectedOrWithdrawn(ProjectTopicRequestStatus previousStatus)
    {
        var previous = ProjectTopicRequest.Restore(
            Guid.NewGuid(),
            TeamId,
            TopicId,
            StudentId,
            previousStatus,
            Now).Request!;
        var repository = new InMemoryProjectTopicRequestRepository(new[] { previous });
        var next = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now.AddHours(1)).Request!;

        var result = await repository.AddAsync(next);

        Assert.That(result.Status, Is.EqualTo(ProjectTopicRequestAddStatus.Added));
    }

    [Test]
    public async Task GetByTeamIdAsync_ReturnsOnlyRequestsForRequestedTeam()
    {
        var teamReq = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now).Request!;
        var otherTeamReq = ProjectTopicRequest.TryCreate(OtherTeamId, TopicId, Guid.NewGuid(), Now).Request!;
        var repository = new InMemoryProjectTopicRequestRepository(new[] { teamReq, otherTeamReq });

        var loaded = await repository.GetByTeamIdAsync(TeamId);

        Assert.Multiple(() =>
        {
            Assert.That(loaded, Has.Count.EqualTo(1));
            Assert.That(loaded[0].TeamId, Is.EqualTo(TeamId));
        });
    }

    [Test]
    public async Task AddAsync_ConcurrentSubmissionsForSameTeamAndTopic_AllowOnlyOne()
    {
        var repository = new InMemoryProjectTopicRequestRepository();

        var tasks = Enumerable.Range(0, 10).Select(i =>
        {
            var request = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now.AddSeconds(i)).Request!;
            return repository.AddAsync(request);
        });

        var results = await Task.WhenAll(tasks);

        Assert.Multiple(() =>
        {
            Assert.That(results.Count(r => r.Status == ProjectTopicRequestAddStatus.Added), Is.EqualTo(1));
            Assert.That(results.Count(r => r.Status == ProjectTopicRequestAddStatus.DuplicatePendingRequest), Is.EqualTo(9));
        });
    }

    [Test]
    public async Task UpdateAsync_PersistsDecisionAndRejectsStaleVersion()
    {
        var request = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now).Request!;
        var repository = new InMemoryProjectTopicRequestRepository(new[] { request });
        var firstRead = await repository.GetByIdAsync(request.Id);
        var staleRead = await repository.GetByIdAsync(request.Id);

        firstRead!.Approve(Guid.NewGuid(), Now.AddMinutes(5));
        var firstUpdate = await repository.UpdateAsync(firstRead);

        staleRead!.Reject(Guid.NewGuid(), Now.AddMinutes(6), "Zastarelo");
        var staleUpdate = await repository.UpdateAsync(staleRead);

        var stored = await repository.GetByIdAsync(request.Id);

        Assert.Multiple(() =>
        {
            Assert.That(firstUpdate.Status, Is.EqualTo(ProjectTopicRequestUpdateStatus.Updated));
            Assert.That(staleUpdate.Status, Is.EqualTo(ProjectTopicRequestUpdateStatus.Conflict));
            Assert.That(stored!.Status, Is.EqualTo(ProjectTopicRequestStatus.Approved));
        });
    }

    [Test]
    public async Task UpdateAsync_RejectsSecondApprovalForSameTeam()
    {
        var first = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now).Request!;
        var second = ProjectTopicRequest.TryCreate(TeamId, Guid.NewGuid(), StudentId, Now.AddMinutes(1)).Request!;
        var repository = new InMemoryProjectTopicRequestRepository(new[] { first, second });

        var loadedFirst = await repository.GetByIdAsync(first.Id);
        var loadedSecond = await repository.GetByIdAsync(second.Id);

        loadedFirst!.Approve(Guid.NewGuid(), Now.AddMinutes(5));
        var firstResult = await repository.UpdateAsync(loadedFirst);

        loadedSecond!.Approve(Guid.NewGuid(), Now.AddMinutes(6));
        var secondResult = await repository.UpdateAsync(loadedSecond);

        var storedSecond = await repository.GetByIdAsync(second.Id);

        Assert.Multiple(() =>
        {
            Assert.That(firstResult.Status, Is.EqualTo(ProjectTopicRequestUpdateStatus.Updated));
            Assert.That(secondResult.Status, Is.EqualTo(ProjectTopicRequestUpdateStatus.TeamAlreadyHasApprovedTopic));
            Assert.That(storedSecond!.Status, Is.EqualTo(ProjectTopicRequestStatus.Pending));
        });
    }

    [Test]
    public async Task UpdateAsync_UnknownRequest_ReturnsNotFound()
    {
        var repository = new InMemoryProjectTopicRequestRepository();
        var request = ProjectTopicRequest.TryCreate(TeamId, TopicId, StudentId, Now).Request!;
        request.Approve(Guid.NewGuid(), Now.AddMinutes(1));

        var result = await repository.UpdateAsync(request);

        Assert.That(result.Status, Is.EqualTo(ProjectTopicRequestUpdateStatus.NotFound));
    }
}
