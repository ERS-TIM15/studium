using Application.ProjectThemes;
using Application.Teams;
using Moq;
using NUnit.Framework;
using Studium.Domain.Entities;

namespace Tests.Application;

[TestFixture]
public sealed class WithdrawProjectThemeRequestHandlerTests
{
    private static readonly Guid Representative = Guid.NewGuid();
    private static readonly Guid OtherStudent = Guid.NewGuid();

    private StudentTeam _team = null!;
    private ProjectThemeRequest _request = null!;
    private Mock<ITeamRepository> _teamRepository = null!;
    private Mock<IProjectThemeRequestRepository> _requestRepository = null!;
    private WithdrawProjectThemeRequestHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _team = StudentTeam.TryCreate(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Tim A",
            Representative,
            2,
            5).Team!;

        _request = ProjectThemeRequest.TryCreate(
            Guid.NewGuid(),
            _team.Id,
            Guid.NewGuid(),
            Representative).Request!;

        _teamRepository = new Mock<ITeamRepository>();
        _teamRepository.Setup(x => x.GetByIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_team);

        _requestRepository = new Mock<IProjectThemeRequestRepository>();
        _requestRepository.Setup(x => x.GetByIdAsync(_request.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_request);
        _requestRepository.Setup(x => x.UpdateAsync(
                It.IsAny<ProjectThemeRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectThemeRequestUpdateResult.Updated());

        _handler = new WithdrawProjectThemeRequestHandler(
            _requestRepository.Object,
            _teamRepository.Object);
    }

    [Test]
    public async Task HandleAsync_RepresentativeWithdrawsSubmittedRequest()
    {
        var result = await _handler.HandleAsync(
            new WithdrawProjectThemeRequestCommand(_request.Id, Representative));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status,
                Is.EqualTo(WithdrawProjectThemeRequestStatus.Withdrawn));
            Assert.That(result.RequestId, Is.EqualTo(_request.Id));
            Assert.That(result.TeamId, Is.EqualTo(_team.Id));
            Assert.That(_request.Status,
                Is.EqualTo(ProjectThemeRequestStatus.Withdrawn));
            Assert.That(_request.IsActive, Is.False);
        });
        _requestRepository.Verify(x => x.UpdateAsync(
            _request,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task HandleAsync_NonRepresentativeIsForbidden()
    {
        var result = await _handler.HandleAsync(
            new WithdrawProjectThemeRequestCommand(_request.Id, OtherStudent));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status,
                Is.EqualTo(WithdrawProjectThemeRequestStatus.Forbidden));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
            Assert.That(_request.Status,
                Is.EqualTo(ProjectThemeRequestStatus.Submitted));
        });
        _requestRepository.Verify(x => x.UpdateAsync(
            It.IsAny<ProjectThemeRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_AlreadyWithdrawnRequestIsInvalidState()
    {
        Assert.That(_request.TryWithdraw(), Is.True);

        var result = await _handler.HandleAsync(
            new WithdrawProjectThemeRequestCommand(_request.Id, Representative));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status,
                Is.EqualTo(WithdrawProjectThemeRequestStatus.InvalidState));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
        });
        _requestRepository.Verify(x => x.UpdateAsync(
            It.IsAny<ProjectThemeRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task HandleAsync_UnknownRequestReturnsNotFound()
    {
        _requestRepository.Setup(x => x.GetByIdAsync(
                Guid.NewGuid(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProjectThemeRequest?)null);

        var result = await _handler.HandleAsync(
            new WithdrawProjectThemeRequestCommand(Guid.NewGuid(), Representative));

        Assert.That(result.Status,
            Is.EqualTo(WithdrawProjectThemeRequestStatus.RequestNotFound));
    }

    [Test]
    public async Task HandleAsync_ConcurrentChangeReturnsConflict()
    {
        _requestRepository.Setup(x => x.UpdateAsync(
                It.IsAny<ProjectThemeRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectThemeRequestUpdateResult.Conflict());

        var result = await _handler.HandleAsync(
            new WithdrawProjectThemeRequestCommand(_request.Id, Representative));

        Assert.That(result.Status,
            Is.EqualTo(WithdrawProjectThemeRequestStatus.Conflict));
    }
}
