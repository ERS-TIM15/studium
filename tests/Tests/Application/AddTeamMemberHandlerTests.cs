using Application.TeamActivities;
using Application.Teams;
using Infrastructure.Teams;
using Moq;
using NUnit.Framework;
using Studium.Domain.Entities;

namespace Tests.Application;

/// <summary>
/// ST-021 (nastavnik uređuje članstvo): dodavanje studenta u tim od strane nastavnika.
/// </summary>
[TestFixture]
public sealed class AddTeamMemberHandlerTests
{
    private static readonly Guid Offering = Guid.NewGuid();
    private static readonly Guid Activity = Guid.NewGuid();
    private static readonly Guid Representative = Guid.NewGuid();
    private static readonly Guid Teacher = Guid.NewGuid();
    private static readonly Guid Student = Guid.NewGuid();

    private StudentTeam _team = null!;
    private List<StudentTeam> _activityTeams = null!;
    private Mock<ITeamRepository> _repository = null!;
    private Mock<ITeamActivityStaffChecker> _staff = null!;
    private Mock<ITeamEnrollmentChecker> _enrollment = null!;
    private AddTeamMemberHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _team = StudentTeam.TryCreate(Offering, Activity, "Tim A", Representative, 2, 3).Team!;
        _activityTeams = new List<StudentTeam> { _team };

        _repository = new Mock<ITeamRepository>();
        _repository.Setup(x => x.GetByIdAsync(_team.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_team);
        _repository.Setup(x => x.GetByProjectActivityAsync(Activity, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _activityTeams);
        _repository.Setup(x => x.UpdateAsync(It.IsAny<StudentTeam>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TeamUpdateResult.Updated());

        _staff = new Mock<ITeamActivityStaffChecker>();
        _staff.Setup(x => x.IsStaffOnOfferingAsync(Teacher, Offering, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _enrollment = new Mock<ITeamEnrollmentChecker>();
        _enrollment.Setup(x => x.IsEnrolledInOfferingAsync(It.IsAny<Guid>(), Offering, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _handler = new AddTeamMemberHandler(_repository.Object, _staff.Object, _enrollment.Object);
    }

    [Test]
    public async Task HandleAsync_TeacherAddsEnrolledStudent()
    {
        var result = await _handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Teacher, Student));

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.Updated));
            Assert.That(result.MemberStudentIds, Is.EqualTo(new[] { Representative, Student }));
        });
        _repository.Verify(x => x.UpdateAsync(_team, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task HandleAsync_UnknownTeam_ReturnsTeamNotFound()
    {
        var result = await _handler.HandleAsync(new AddTeamMemberCommand(Guid.NewGuid(), Teacher, Student));

        Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.TeamNotFound));
        VerifyNotUpdated();
    }

    [Test]
    public async Task HandleAsync_UserWhoIsNotStaffOnOffering_ReturnsForbidden()
    {
        var result = await _handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Representative, Student));

        Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.Forbidden));
        Assert.That(_team.IsMember(Student), Is.False);
        VerifyNotUpdated();
    }

    [Test]
    public async Task HandleAsync_StudentNotEnrolledInOffering_IsRejected()
    {
        _enrollment.Setup(x => x.IsEnrolledInOfferingAsync(Student, Offering, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Teacher, Student));

        AssertRejected(result);
    }

    [Test]
    public async Task HandleAsync_StudentAlreadyMember_IsRejected()
    {
        var result = await _handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Teacher, Representative));

        AssertRejected(result);
    }

    [Test]
    public async Task HandleAsync_StudentInAnotherTeamOfSameActivity_IsRejected()
    {
        var otherTeam = StudentTeam.TryCreate(Offering, Activity, "Tim B", Student, 2, 3).Team!;
        _activityTeams.Add(otherTeam);

        var result = await _handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Teacher, Student));

        AssertRejected(result);
    }

    [Test]
    public async Task HandleAsync_StudentInTeamOfDifferentActivity_IsAdded()
    {
        // Pravi memorijski repozitorijum, da filtriranje po aktivnosti zaista bude provereno.
        var teamOfOtherActivity = StudentTeam.TryCreate(Offering, Guid.NewGuid(), "Tim B", Student, 2, 3).Team!;
        var repository = new InMemoryTeamRepository(new[] { _team, teamOfOtherActivity });
        var handler = new AddTeamMemberHandler(repository, _staff.Object, _enrollment.Object);

        var result = await handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Teacher, Student));
        var stored = await repository.GetByIdAsync(_team.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.Updated));
            Assert.That(stored!.IsMember(Student), Is.True);
        });
    }

    [Test]
    public async Task HandleAsync_LastFreePlace_IsFilledAndNextStudentRejected()
    {
        var last = await _handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Teacher, Guid.NewGuid()));
        var second = await _handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Teacher, Guid.NewGuid()));
        var overMax = await _handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Teacher, Student));

        Assert.Multiple(() =>
        {
            Assert.That(last.Status, Is.EqualTo(TeamMembershipStatus.Updated));
            Assert.That(second.Status, Is.EqualTo(TeamMembershipStatus.Updated));
            Assert.That(overMax.Status, Is.EqualTo(TeamMembershipStatus.Rejected));
            Assert.That(_team.MemberStudentIds, Has.Count.EqualTo(_team.MaxSize));
        });
    }

    [Test]
    public async Task HandleAsync_ConcurrentChange_ReturnsConflict()
    {
        _repository.Setup(x => x.UpdateAsync(It.IsAny<StudentTeam>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TeamUpdateResult.Conflict());

        var result = await _handler.HandleAsync(new AddTeamMemberCommand(_team.Id, Teacher, Student));

        Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.Conflict));
    }

    private void AssertRejected(TeamMembershipResult result)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(TeamMembershipStatus.Rejected));
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
            Assert.That(_team.MemberStudentIds, Is.EqualTo(new[] { Representative }));
        });
        VerifyNotUpdated();
    }

    private void VerifyNotUpdated() =>
        _repository.Verify(x => x.UpdateAsync(It.IsAny<StudentTeam>(), It.IsAny<CancellationToken>()), Times.Never);
}
