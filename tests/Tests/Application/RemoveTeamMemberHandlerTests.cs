using Application.TeamActivities;
using Application.Teams;
using Moq;
using NUnit.Framework;
using Studium.Domain.Entities;

namespace Tests.Application;

/// <summary>
/// ST-021 (nastavnik uređuje članstvo): uklanjanje studenta iz tima od strane nastavnika.
/// </summary>
[TestFixture]
public sealed class RemoveTeamMemberHandlerTests
{
    private static readonly Guid Offering = Guid.NewGuid();
    private static readonly Guid Representative = Guid.NewGuid();
    private static readonly Guid Teacher = Guid.NewGuid();
    private static readonly Guid Student = Guid.NewGuid();

    private StudentTeam _team = null!;
    private Mock<ITeamRepository> _repository = null!;
    private Mock<ITeamActivityStaffChecker> _staff = null!;
    private RemoveTeamMemberHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _team = StudentTeam.TryCreate(Offering, Guid.NewGuid(), "Tim A", Representative, 2, 5).Team!;
        _team.AddMember(Student);

        _repository = new Mock<ITeamRepository>();
        _repository.Setup(x => x.GetByIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_team);
        _repository.Setup(x => x.UpdateAsync(It.IsAny<StudentTeam>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TeamUpdateResult.Updated());

        _staff = new Mock<ITeamActivityStaffChecker>();
        _staff.Setup(x => x.IsStaffOnOfferingAsync(Teacher, Offering, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _handler = new RemoveTeamMemberHandler(_repository.Object, _staff.Object);
    }

    [Test]
    public async Task HandleAsync_TeacherRemovesStudent_EvenBelowMinSize()
    {
        var result = await _handler.HandleAsync(new RemoveTeamMemberCommand(_team.Id, Teacher, Student));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.Updated));
            Assert.That(result.MemberStudentIds, Is.EqualTo(new[] { Representative }));
        });
        _repository.Verify(x => x.UpdateAsync(_team, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task HandleAsync_UnknownTeam_ReturnsTeamNotFound()
    {
        var result = await _handler.HandleAsync(new RemoveTeamMemberCommand(Guid.NewGuid(), Teacher, Student));

        Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.TeamNotFound));
        VerifyNotUpdated();
    }

    [Test]
    public async Task HandleAsync_UserWhoIsNotStaffOnOffering_ReturnsForbidden()
    {
        var result = await _handler.HandleAsync(new RemoveTeamMemberCommand(_team.Id, Representative, Student));

        Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.Forbidden));
        Assert.That(_team.IsMember(Student), Is.True);
        VerifyNotUpdated();
    }

    [Test]
    public async Task HandleAsync_StudentWhoIsNotMember_IsRejected()
    {
        var result = await _handler.HandleAsync(new RemoveTeamMemberCommand(_team.Id, Teacher, Guid.NewGuid()));

        AssertRejected(result);
    }

    [Test]
    public async Task HandleAsync_Representative_IsRejected()
    {
        var result = await _handler.HandleAsync(new RemoveTeamMemberCommand(_team.Id, Teacher, Representative));

        AssertRejected(result);
    }

    [Test]
    public async Task HandleAsync_ConcurrentChange_ReturnsConflict()
    {
        _repository.Setup(x => x.UpdateAsync(It.IsAny<StudentTeam>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TeamUpdateResult.Conflict());

        var result = await _handler.HandleAsync(new RemoveTeamMemberCommand(_team.Id, Teacher, Student));

        Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.Conflict));
    }

    private void AssertRejected(TeamMembershipResult result)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.Rejected));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
            Assert.That(_team.MemberStudentIds, Is.EqualTo(new[] { Representative, Student }));
        });
        VerifyNotUpdated();
    }

    private void VerifyNotUpdated() =>
        _repository.Verify(x => x.UpdateAsync(It.IsAny<StudentTeam>(), It.IsAny<CancellationToken>()), Times.Never);
}
