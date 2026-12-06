using Application.ProjectTopics;
using Application.Teams;
using Domain.ProjectTopics;
using Moq;
using NUnit.Framework;
using Studium.Domain.Entities;

namespace Tests.Application;

[TestFixture]
public sealed class ReviewProjectTopicRequestHandlerTests
{
    private static readonly Guid OfferingId = Guid.NewGuid();
    private static readonly Guid ActivityId = Guid.NewGuid();
    private static readonly Guid TopicId = Guid.NewGuid();
    private static readonly Guid RepresentativeId = Guid.NewGuid();
    private static readonly Guid TeacherId = Guid.NewGuid();
    private static readonly DateTimeOffset SubmittedAt = new(2026, 12, 6, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ReviewedAt = new(2026, 12, 6, 16, 0, 0, TimeSpan.Zero);

    private StudentTeam _team = null!;
    private ProjectTopicRequest _request = null!;
    private Mock<IProjectTopicRequestReviewRepository> _requestRepository = null!;
    private Mock<ITeamRepository> _teamRepository = null!;
    private Mock<IProjectTopicStaffChecker> _staffChecker = null!;
    private ReviewProjectTopicRequestHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _team = StudentTeam.TryCreate(OfferingId, ActivityId, "Tim A", RepresentativeId, 2, 5).Team!;
        _request = ProjectTopicRequest.TryCreate(_team.Id, TopicId, RepresentativeId, SubmittedAt).Request!;

        _requestRepository = new Mock<IProjectTopicRequestReviewRepository>();
        _requestRepository.Setup(x => x.GetByIdAsync(_request.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_request);
        _requestRepository.Setup(x => x.UpdateAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectTopicRequestUpdateResult.Updated());

        _teamRepository = new Mock<ITeamRepository>();
        _teamRepository.Setup(x => x.GetByIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_team);

        _staffChecker = new Mock<IProjectTopicStaffChecker>();
        _staffChecker.Setup(x => x.IsStaffOnOfferingAsync(TeacherId, OfferingId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _handler = new ReviewProjectTopicRequestHandler(
            _requestRepository.Object,
            _teamRepository.Object,
            _staffChecker.Object,
            new FixedTimeProvider(ReviewedAt));
    }

    [Test]
    public async Task HandleAsync_CourseTeacherApprovesPendingRequest_UpdatesRepository()
    {
        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            _request.Id,
            TeacherId,
            ProjectTopicRequestDecision.Approve));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.Updated));
            Assert.That(result.Request!.Id, Is.EqualTo(_request.Id));
            Assert.That(result.Request.Status, Is.EqualTo("Odobren"));
            Assert.That(result.Request.ReviewedByTeacherId, Is.EqualTo(TeacherId));
            Assert.That(result.Request.ReviewedAtUtc, Is.EqualTo(ReviewedAt));
            Assert.That(result.Request.RejectionReason, Is.Null);
        });
        _requestRepository.Verify(x => x.UpdateAsync(_request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task HandleAsync_CourseTeacherRejectsPendingRequest_StoresReason()
    {
        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            _request.Id,
            TeacherId,
            ProjectTopicRequestDecision.Reject,
            "Tema je već zauzeta"));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Request!.Status, Is.EqualTo("Odbijen"));
            Assert.That(result.Request.RejectionReason, Is.EqualTo("Tema je već zauzeta"));
        });
        _requestRepository.Verify(x => x.UpdateAsync(_request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task HandleAsync_NonStaffUser_ReturnsForbiddenWithoutUpdating()
    {
        var studentId = Guid.NewGuid();

        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            _request.Id,
            studentId,
            ProjectTopicRequestDecision.Approve));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.Forbidden));
            Assert.That(_request.Status, Is.EqualTo(ProjectTopicRequestStatus.Pending));
        });
        _requestRepository.Verify(
            x => x.UpdateAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task HandleAsync_UnknownRequest_ReturnsRequestNotFound()
    {
        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            Guid.NewGuid(),
            TeacherId,
            ProjectTopicRequestDecision.Approve));

        Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.RequestNotFound));
        _teamRepository.Verify(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_MissingTeam_ReturnsTeamNotFound()
    {
        _teamRepository.Setup(x => x.GetByIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((StudentTeam?)null);

        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            _request.Id,
            TeacherId,
            ProjectTopicRequestDecision.Approve));

        Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.TeamNotFound));
        _requestRepository.Verify(
            x => x.UpdateAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task HandleAsync_EmptyRequestId_ReturnsInvalidRequest()
    {
        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            Guid.Empty,
            TeacherId,
            ProjectTopicRequestDecision.Approve));

        Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.InvalidRequest));
    }

    [Test]
    public async Task HandleAsync_EmptyTeacherId_ReturnsForbidden()
    {
        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            _request.Id,
            Guid.Empty,
            ProjectTopicRequestDecision.Approve));

        Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.Forbidden));
        _requestRepository.Verify(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_AlreadyDecidedRequest_ReturnsInvalidStateWithoutUpdating()
    {
        _request.Approve(TeacherId, SubmittedAt.AddMinutes(10));

        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            _request.Id,
            TeacherId,
            ProjectTopicRequestDecision.Reject,
            "Naknadno"));

        Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.InvalidState));
        _requestRepository.Verify(
            x => x.UpdateAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task HandleAsync_TeamAlreadyHasApprovedTopic_MapsRepositoryRejection()
    {
        _requestRepository.Setup(x => x.UpdateAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectTopicRequestUpdateResult.TeamAlreadyHasApprovedTopic());

        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            _request.Id,
            TeacherId,
            ProjectTopicRequestDecision.Approve));

        Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.TeamAlreadyHasApprovedTopic));
    }

    [Test]
    public async Task HandleAsync_RepositoryConflict_ReturnsConflict()
    {
        _requestRepository.Setup(x => x.UpdateAsync(It.IsAny<ProjectTopicRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectTopicRequestUpdateResult.Conflict());

        var result = await _handler.HandleAsync(new ReviewProjectTopicRequestCommand(
            _request.Id,
            TeacherId,
            ProjectTopicRequestDecision.Approve));

        Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.Conflict));
    }

    [Test]
    public async Task HandleAsync_CanceledToken_ReturnsCanceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await _handler.HandleAsync(
            new ReviewProjectTopicRequestCommand(_request.Id, TeacherId, ProjectTopicRequestDecision.Approve),
            cts.Token);

        Assert.That(result.Status, Is.EqualTo(ReviewProjectTopicRequestStatus.Canceled));
        _requestRepository.Verify(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
