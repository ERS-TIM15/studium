using Application.ProjectTopics;
using Application.Teams;
using Domain.ProjectTopics;
using Moq;
using NUnit.Framework;
using Studium.Domain.Entities;

namespace Tests.Application;

[TestFixture]
public sealed class SubmitProjectTopicRequestHandlerTests
{
    private static readonly Guid OfferingId = Guid.NewGuid();
    private static readonly Guid ActivityId = Guid.NewGuid();
    private static readonly Guid RepresentativeId = Guid.NewGuid();
    private static readonly Guid TopicId = Guid.NewGuid();
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 6, 14, 0, 0, TimeSpan.Zero);

    private StudentTeam _team = null!;
    private Mock<ITeamRepository> _teamRepository = null!;
    private Mock<IProjectTopicReader> _topicReader = null!;
    private Mock<IProjectTopicRequestRepository> _requestRepository = null!;
    private FakeTimeProvider _timeProvider = null!;
    private SubmitProjectTopicRequestHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _team = StudentTeam.TryCreate(OfferingId, ActivityId, "Tim A", RepresentativeId, 2, 5).Team!;

        _teamRepository = new Mock<ITeamRepository>();
        _teamRepository.Setup(x => x.GetByIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_team);

        _topicReader = new Mock<IProjectTopicReader>();
        _topicReader.Setup(x => x.GetByIdAsync(TopicId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProjectTopicSummary(TopicId, ActivityId));

        _requestRepository = new Mock<IProjectTopicRequestRepository>();
        _requestRepository.Setup(x => x.GetByTeamIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ProjectTopicRequest>());
        _requestRepository.Setup(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectTopicRequestAddResult.Added());

        _timeProvider = new FakeTimeProvider(FixedNow);
        _handler = new SubmitProjectTopicRequestHandler(
            _teamRepository.Object,
            _topicReader.Object,
            _requestRepository.Object,
            _timeProvider);
    }

    [Test]
    public async Task HandleAsync_RepresentativeSubmitsPendingRequest()
    {
        ProjectTopicRequest? stored = null;
        _requestRepository.Setup(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()))
            .Callback<ProjectTopicRequest?, CancellationToken>((req, _) => stored = req)
            .ReturnsAsync(ProjectTopicRequestAddResult.Added());

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, RepresentativeId));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.Submitted));
            Assert.That(result.Request, Is.Not.Null);
            Assert.That(result.Request!.TeamId, Is.EqualTo(_team.Id));
            Assert.That(result.Request.ProjectTopicId, Is.EqualTo(TopicId));
            Assert.That(result.Request.RequestedByStudentId, Is.EqualTo(RepresentativeId));
            Assert.That(result.Request.Status, Is.EqualTo("Na čekanju"));
            Assert.That(result.Request.SubmittedAtUtc, Is.EqualTo(FixedNow));
            Assert.That(stored, Is.Not.Null);
            Assert.That(stored!.Status, Is.EqualTo(ProjectTopicRequestStatus.Pending));
        });
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase(ProjectTopicRequestStatus.Rejected)]
    [TestCase(ProjectTopicRequestStatus.Withdrawn)]
    public async Task HandleAsync_AllowsNewRequestWhenPreviousForSameTopicWasRejectedOrWithdrawn(
        ProjectTopicRequestStatus previousStatus)
    {
        var previous = ProjectTopicRequest.Restore(
            Guid.NewGuid(),
            _team.Id,
            TopicId,
            RepresentativeId,
            previousStatus,
            FixedNow.AddDays(-1)).Request!;

        _requestRepository.Setup(x => x.GetByTeamIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { previous });

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, RepresentativeId));

        Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.Submitted));
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task HandleAsync_AllowsPendingRequestForDifferentTopicWhenNoneApproved()
    {
        var otherTopicId = Guid.NewGuid();
        var pendingOther = ProjectTopicRequest.TryCreate(
            _team.Id,
            otherTopicId,
            RepresentativeId,
            FixedNow.AddHours(-2)).Request!;

        _requestRepository.Setup(x => x.GetByTeamIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { pendingOther });

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, RepresentativeId));

        Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.Submitted));
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task HandleAsync_RejectsEmptyRequesterId()
    {
        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, Guid.Empty));

        Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.Forbidden));
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_RejectsEmptyTeamId()
    {
        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(Guid.Empty, TopicId, RepresentativeId));

        Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.InvalidRequest));
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_RejectsEmptyTopicId()
    {
        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, Guid.Empty, RepresentativeId));

        Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.InvalidRequest));
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_ReturnsTeamNotFoundForUnknownTeam()
    {
        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(Guid.NewGuid(), TopicId, RepresentativeId));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.TeamNotFound));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
        });
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_RejectsStudentWhoIsNotRepresentative()
    {
        var otherStudent = Guid.NewGuid();

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, otherStudent));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.Forbidden));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
        });
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_ReturnsTopicNotFoundForUnknownTopic()
    {
        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, Guid.NewGuid(), RepresentativeId));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.TopicNotFound));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
        });
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_RejectsTopicFromDifferentProjectActivity()
    {
        var wrongActivityTopicId = Guid.NewGuid();
        _topicReader.Setup(x => x.GetByIdAsync(wrongActivityTopicId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProjectTopicSummary(wrongActivityTopicId, Guid.NewGuid()));

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, wrongActivityTopicId, RepresentativeId));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.TopicActivityMismatch));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
        });
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_RejectsDuplicatePendingRequestForSameTopic()
    {
        var existingPending = ProjectTopicRequest.TryCreate(
            _team.Id,
            TopicId,
            RepresentativeId,
            FixedNow.AddMinutes(-10)).Request!;

        _requestRepository.Setup(x => x.GetByTeamIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { existingPending });

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, RepresentativeId));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.DuplicatePendingRequest));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
        });
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_RejectsWhenTeamAlreadyHasApprovedTopic()
    {
        var approvedOther = ProjectTopicRequest.Restore(
            Guid.NewGuid(),
            _team.Id,
            Guid.NewGuid(),
            RepresentativeId,
            ProjectTopicRequestStatus.Approved,
            FixedNow.AddDays(-2)).Request!;

        _requestRepository.Setup(x => x.GetByTeamIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { approvedOther });

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, RepresentativeId));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.TeamAlreadyHasApprovedTopic));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
        });
        _requestRepository.Verify(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_MapsConcurrentDuplicatePendingFromRepository()
    {
        _requestRepository.Setup(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectTopicRequestAddResult.DuplicatePendingRequest());

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, RepresentativeId));

        Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.DuplicatePendingRequest));
    }

    [Test]
    public async Task HandleAsync_MapsConcurrentApprovedConflictFromRepository()
    {
        _requestRepository.Setup(x => x.AddAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectTopicRequestAddResult.TeamAlreadyHasApprovedTopic());

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, RepresentativeId));

        Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.TeamAlreadyHasApprovedTopic));
    }

    [Test]
    public async Task HandleAsync_ReturnsCanceledWhenTokenAlreadyCanceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await _handler.HandleAsync(
            new SubmitProjectTopicRequestCommand(_team.Id, TopicId, RepresentativeId),
            cts.Token);

        Assert.That(result.Status, Is.EqualTo(SubmitProjectTopicRequestStatus.Canceled));
        _teamRepository.Verify(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FakeTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
