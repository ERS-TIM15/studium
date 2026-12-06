using System;
using System.Security.Claims;
using Api.Authentication;
using Api.Contracts;
using Api.Home;
using Api.Identity;
using Api.Materials;
using Api.ProjectTopics;
using Application.Activities;
using Application.TeamActivities;
using Application.Courses;
using Application.Users;
using Infrastructure.Courses;
using Application.Dashboard;
using Domain.Dashboard;
using Infrastructure.Dashboard;
using Application.Engagements;
using Application.Enrollments;
using Application.Identity;
using Application.Access;
using Application.Assignments;
using Domain.Staff;
using Infrastructure.Assignments;
using Infrastructure.Demo;
using Application.Users;
using Infrastructure.Users;
using Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Application.Home;
using Infrastructure.Activities;
using Infrastructure.TeamActivities;
// Iz main (ST-006 i drugi timovi)
using Application.Interfaces;
using Application.Materials;
using Application.ProjectTopics;
using Application.Services;
using Application.Teams;
using Infrastructure.Materials;
using Infrastructure.Repositories;
using Microsoft.AspNetCore.Mvc;

// ST-006: upis studenta na izvođenje
using Application.CourseEnrollments;
using Infrastructure.CourseEnrollments;
using Api.CourseEnrollments;

using Application.Submissions;
using Infrastructure.Submissions;


var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<InMemoryCourseStore>();
builder.Services.AddSingleton<
    ICourseCreationRepository,
    InMemoryCourseCreationRepository>();
builder.Services.AddScoped<CreateCourseHandler>();
builder.Services.AddSingleton<ICourseReader>(_ => DemoData.CreateCourseReader());
builder.Services.AddScoped<ListCoursesHandler>();
builder.Services.AddSingleton<IUserRepository>(_ => new InMemoryUserRepository(DemoUsers.Seed()));
builder.Services.AddScoped<AdministratorGuard>();
builder.Services.AddScoped<SearchCoursesHandler>();
builder.Services.AddScoped<GetCourseHandler>();

// Iz main (ST-006): upisi i pristup izvođenju preko kontrolera.
builder.Services.AddControllers();
// ST-006: jedna evidencija članstva za upis, pretragu i prekid (bez nezavisnih kopija).
builder.Services.AddSingleton(_ => new InMemoryCourseEnrollmentRepository(DemoData.CreateEnrollments()));
builder.Services.AddSingleton<IEnrollmentRepository>(sp => sp.GetRequiredService<InMemoryCourseEnrollmentRepository>());
builder.Services.AddSingleton<ICourseEnrollmentRepository>(sp => sp.GetRequiredService<InMemoryCourseEnrollmentRepository>());
builder.Services.AddSingleton<IOfferingAccessReader>(_ => DemoData.CreateOfferingAccessReader());
builder.Services.AddScoped<EnrollmentService>();
builder.Services.AddScoped<EnrollStudentHandler>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<InMemoryAssignmentDraftWriter>();
builder.Services.AddSingleton<IAssignmentDraftWriter>(
    services => services.GetRequiredService<InMemoryAssignmentDraftWriter>());
builder.Services.AddSingleton<IAssignmentRepository>(
    services => services.GetRequiredService<InMemoryAssignmentDraftWriter>());
builder.Services.AddScoped<IAssignmentCreationAccess>(services =>
{
    var user = services.GetRequiredService<IHttpContextAccessor>().HttpContext?.User;
    var offeringAccess = services.GetRequiredService<IOfferingAccessReader>();
    var usesSession = user?.Identity?.AuthenticationType == SessionAuthenticationHandler.SchemeName;
    if (usesSession)
    {
        // Sesija daje identitet, a uloga nastavnika se proverava za traženo izvođenje.
        offeringAccess = new SessionAssignmentOfferingAccess(services.GetRequiredService<IStaffOfferingsReader>());
    }

    UserContext? currentUser = null;
    if (user?.Identity?.IsAuthenticated == true &&
        (usesSession || user.IsInRole(nameof(UserRole.Teacher))) &&
        Guid.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) &&
        userId != Guid.Empty)
    {
        currentUser = new UserContext(userId, UserRole.Teacher);
    }

    return new AssignmentCreationAccess(currentUser, offeringAccess);
});
builder.Services.AddScoped<CreateAssignmentHandler>();

// US-7.6: registar podržanih funkcija (ST-007); neispravna konfiguracija zaustavlja pokretanje.
var featureRegistry = SupportedFeatures.CreateRegistry();
if (!featureRegistry.IsSuccess)
{
    Console.Error.WriteLine($"Registar podržanih funkcija nije ispravan: {featureRegistry.Error}");
    Environment.ExitCode = 1;
    return;
}
builder.Services.AddSingleton(featureRegistry.Value!);
builder.Services.AddScoped<FilterSupportedActivitiesHandler>();
// US-7.1: izvođenja na koja je student upisan
builder.Services.AddSingleton<IStudentOfferingsReader>(_ => DemoData.CreateStudentOfferingsReader());
builder.Services.AddScoped<ListStudentOfferingsHandler>();

// US-7.2: izvođenja na kojima je korisnik angažovan, uz listu upisa iz US-7.1
builder.Services.AddSingleton<IStaffOfferingsReader>(_ => DemoData.CreateStaffOfferingsReader());
builder.Services.AddScoped<IMyOfferingsQuery, ListMyOfferingsHandler>();

// US-7.3: pravo pravilo otvorene aktivnosti
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<InMemoryActivityStore>();
builder.Services.AddSingleton<IActivityReader>(sp => sp.GetRequiredService<InMemoryActivityStore>());
builder.Services.AddSingleton<IActivitySubmissionReader>(sp => sp.GetRequiredService<InMemoryActivityStore>());
// US-7.9: pojedinačni rokovi (ST-015); kad ST-015 uđe u main, ovde ide adapter nad njihovim IRokoviRepository.
builder.Services.AddSingleton<IIndividualDeadlineReader>(sp => sp.GetRequiredService<InMemoryActivityStore>());
builder.Services.AddSingleton<IOpenActivityCounter, OpenActivityCounter>();

// US-7.4: servis početnog pregleda (spaja US-7.1, US-7.2 i US-7.3; veze prema US-7.6)
builder.Services.AddScoped<GetHomeOverviewHandler>();

// US-7.10: veze ka svakom otvorenom zadatku i provera ovlašćenja pri otvaranju veze
builder.Services.AddSingleton<IOpenTaskLinkReader, OpenTaskLinkReader>();
builder.Services.AddScoped<CheckContentAccessHandler>();

// US-7.5: identitet iz sesije. Privremeni memorijski adapteri dok se ne integrišu ST-001 i ST-002;
// tada se samo ove dve registracije porta preusmere na njihove evidencije.
builder.Services.AddSingleton<InMemorySessionReader>();
builder.Services.AddSingleton<ISessionReader>(sp => sp.GetRequiredService<InMemorySessionReader>());
builder.Services.AddSingleton<InMemoryAccountStatusReader>();
builder.Services.AddSingleton<IAccountStatusReader>(sp => sp.GetRequiredService<InMemoryAccountStatusReader>());
builder.Services.AddScoped<ResolveSessionUserHandler>();

// Integracija ST-007 i main: u aplikaciji postoje dve prijave.
//  - StudiumSession (US-7.5): token sesije u zaglavlju "Authorization: Bearer ...";
//  - Demo (main, drugi tim): zaglavlje X-Demo-UserId, samo u Development/KT1.
// Podrazumevana šema samo prosleđuje zahtev: sa Bearer tokenom ide na sesiju, inače na Demo.
// Tako [Authorize] kontroleri drugog tima rade kao i pre, a ST-007 endpointi traže
// politiku "StudiumSessionOnly", pa za njih važi SAMO sesija (ID se nikad ne uzima iz zahteva).
const string DefaultScheme = "StudiumOrDemo";
const string SessionOnlyPolicy = HomeEndpoints.SessionOnlyPolicy;

builder.Services
    .AddAuthentication(DefaultScheme)
    .AddPolicyScheme(DefaultScheme, DefaultScheme, options =>
    {
        options.ForwardDefaultSelector = context =>
            context.Request.Headers.Authorization.ToString()
                .StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? SessionAuthenticationHandler.SchemeName
                : DemoAuthHandler.SchemeName;
    })
    .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(
        SessionAuthenticationHandler.SchemeName, _ => { })
    .AddScheme<AuthenticationSchemeOptions, DemoAuthHandler>(
        DemoAuthHandler.SchemeName, _ => { });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(SessionOnlyPolicy, policy => policy
        .AddAuthenticationSchemes(SessionAuthenticationHandler.SchemeName)
        .RequireAuthenticatedUser());
});

// Memorijski adapter mora biti singleton da bi aktivnosti preživele između zahteva.
builder.Services.AddSingleton<ITeamActivityRepository>(_ => DemoData.CreateTeamActivityRepository());
// ST-004: aktivnosti se vezuju za izvođenje predmeta. Ruta, rukovaoci, domen i
// repozitorijum ostaju isti; menja se samo čitalac konteksta. Demo spisak izvođenja
// (DemoActivityOfferings) se zamenjuje ST-004 čitaocem kada njihov model uđe u main.
builder.Services.AddSingleton<ITeamActivityContextReader>(serviceProvider =>
    new OfferingTeamActivityContextReader(
        serviceProvider.GetRequiredService<ICourseReader>(),
        DemoActivityOfferings.Create()));
builder.Services.AddScoped<CreateTeamActivityHandler>();
builder.Services.AddScoped<ListTeamActivitiesHandler>();

// Memorijski adapter mora biti singleton da bi izmene timova preživele između zahteva.
builder.Services.AddSingleton<ITeamRepository>(_ => DemoData.CreateTeamRepository());
builder.Services.AddScoped<SetTeamInviteOnlyHandler>();

// ST-022 (podnošenje i odlučivanje o zahtevima za projektnu temu): jedna evidencija
// u memoriji za podnošenje i prihvatanje/odbijanje (ISP portovi nad istim adapterom).
builder.Services.AddSingleton<IProjectTopicReader>(_ => DemoData.CreateProjectTopicReader());
builder.Services.AddSingleton(_ => new Infrastructure.ProjectTopics.InMemoryProjectTopicRequestRepository());
builder.Services.AddSingleton<IProjectTopicRequestRepository>(
    sp => sp.GetRequiredService<Infrastructure.ProjectTopics.InMemoryProjectTopicRequestRepository>());
builder.Services.AddSingleton<IProjectTopicRequestReviewRepository>(
    sp => sp.GetRequiredService<Infrastructure.ProjectTopics.InMemoryProjectTopicRequestRepository>());
builder.Services.AddSingleton<IProjectTopicStaffChecker>(_ => DemoData.CreateProjectTopicStaffChecker());
builder.Services.AddScoped<SubmitProjectTopicRequestHandler>();
builder.Services.AddScoped<ReviewProjectTopicRequestHandler>();

// ST-009: memorijsko skladište materijala do odluke o bazi (ADR).
builder.Services.AddSingleton<IMaterialRepository, InMemoryMaterialRepository>();
builder.Services.AddScoped<CreateMaterialHandler>();
// ST-005 još nije integrisan: privremeni adapter bez angažovanja odbija sve (403).
builder.Services.AddSingleton<IOfferingStaffChecker>(_ => DemoData.CreateOfferingStaffChecker());
// ST-021: provera osoblja za timske aktivnosti je odvojena od ST-009 materijala.
builder.Services.AddSingleton<ITeamActivityStaffChecker>(_ => DemoData.CreateTeamActivityStaffChecker());

// ST-009 (US-05): dozvoljeni tipovi i maksimalna veličina priloga iz konfiguracije.
// Nedostajuća ili neispravna konfiguracija zaustavlja pokretanje umesto da prihvati sve.
var attachmentSection = builder.Configuration.GetSection("MaterialAttachments");
var attachmentPolicy = AttachmentUploadPolicy.Create(
    attachmentSection.GetSection("AllowedExtensions").Get<string[]>(),
    attachmentSection.GetValue<long>("MaxSizeInBytes"));
if (attachmentPolicy.IsFailure)
{
    // TODO(ST-009 Result): otvoreno pitanje iz ADR-0005 – kako zaustaviti pokretanje bez izuzetka.
    // Do odluke se postupa isto kao za 'MaterialAttachments:StorageRootPath' ispod.
    throw new InvalidOperationException(attachmentPolicy.Error.Message);
}
builder.Services.AddSingleton(attachmentPolicy.Value);

// ST-009 (US-04): skladište sadržaja priloga na disku (ADR-0001) i podaci o prilozima.
// Relativna putanja se računa od korena aplikacije; bez konfiguracije pokretanje se zaustavlja.
var storageRootPath = attachmentSection.GetValue<string>("StorageRootPath");
if (string.IsNullOrWhiteSpace(storageRootPath))
{
    throw new InvalidOperationException(
        "Nije zadat 'MaterialAttachments:StorageRootPath' (direktorijum za priloge).");
}
builder.Services.AddSingleton<IAttachmentFileStorage>(new LocalDiskAttachmentFileStorage(
    Path.Combine(builder.Environment.ContentRootPath, storageRootPath)));
builder.Services.AddSingleton<IMaterialAttachmentRepository, InMemoryMaterialAttachmentRepository>();
builder.Services.AddScoped<AttachFileToMaterialHandler>();
builder.Services.AddScoped<UploadMaterialAttachmentsHandler>();
builder.Services.AddScoped<RemoveMaterialAttachmentHandler>();

// ST-009 (US-03): memorijsko skladište spoljnih veza materijala do odluke o bazi (ADR-0003).
// HTTP endpoint za dodavanje veze još nije dodat.
builder.Services.AddSingleton<IMaterialExternalLinkRepository, InMemoryMaterialExternalLinkRepository>();
builder.Services.AddScoped<AddMaterialExternalLinkHandler>();

builder.Services.AddSingleton<ISubmissionRepository, InMemorySubmissionRepository>();
builder.Services.AddScoped<ICurrentUser, HttpCurrentStudent>();
builder.Services.AddScoped<GetOwnSubmissionHandler>();

builder.Services.AddScoped<CreateUserHandler>();

var app = builder.Build();

// US-7.7: početna strana (wwwroot/index.html) i njeni statički fajlovi.
// Stranica ne sadrži podatke; kartice dobija tek preko zaštićenog GET /pocetna.
app.UseDefaultFiles();
app.UseStaticFiles();

// US-7.7: samo u Development okruženju pravi se sesija demo studenta,
// da se kartice mogu prikazati dok ST-002 ne uvede prijavu.
if (app.Environment.IsDevelopment())
{
    var demoToken = DemoSession.StartForDemoStudent(
        app.Services.GetRequiredService<InMemorySessionReader>(),
        app.Services.GetRequiredService<InMemoryAccountStatusReader>());
    app.Logger.LogInformation("Demo token sesije studenta (samo Development): {DemoToken}", demoToken);


    // US-7.8: demo nastavnik i asistentkinja, da se vidi sekcija „Predajem” sa oznakom uloge.
    var sessions = app.Services.GetRequiredService<InMemorySessionReader>();
    var accounts = app.Services.GetRequiredService<InMemoryAccountStatusReader>();
    app.Logger.LogInformation("Demo token sesije nastavnika (samo Development): {DemoToken}",
        DemoSession.StartForDemoTeacher(sessions, accounts));
    app.Logger.LogInformation("Demo token sesije asistentkinje (samo Development): {DemoToken}",
        DemoSession.StartForDemoAssistant(sessions, accounts));

    // US-7.10: demo zadaci na ERS (jedan objavljen, jedan nacrt), da se vide veze ka zadacima.
    DemoActivities.Seed(
        app.Services.GetRequiredService<InMemoryActivityStore>(),
        app.Services.GetRequiredService<TimeProvider>());

}


// US-7.5: svaki zahtev prolazi proveru sesije pre endpointa.
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// Iz main (ST-006): kontroleri, npr. EnrollmentsController ([Authorize], prijava preko Demo šeme).
app.MapControllers();

// ST-006: endpoint za upis studenta je u src/Api/CourseEnrollments/EnrollmentEndpoints.cs.
app.MapEnrollmentEndpoints();

// Javno dostupan demonstracioni endpoint, bez autentifikacije:
// ne predstavlja funkcionalnost ST-003 i ne koristiti ga za stvarne podatke.
app.MapGet("/demo/courses", async (
    ListCoursesHandler handler,
    CancellationToken cancellationToken) =>
{
    var courses = await handler.HandleAsync(cancellationToken);
    return Results.Ok(courses);
});

app.MapGet("/courses", async (
    string? query,
    SearchCoursesHandler handler,
    CancellationToken cancellationToken) =>
{
    var courses = await handler.HandleAsync(query, cancellationToken);
    return Results.Ok(courses);
});

// Demonstracioni tok aktivnosti: memorijski adapter, bez trajnog skladišta.
// Oznaka konteksta je oblika OZNAKA-GODINA-xxxxx (npr. ERS-2026-27-00001); razrešava
// je ITeamActivityContextReader, pa se kasnije može zameniti ST-004 čitaocem.
// ST-021: aktivnost kreira samo nastavno osoblje izvođenja. Identitet dolazi isključivo
// iz sesije (US-7.5); nema zaglavlja koje klijent bira.
app.MapPost("/Course/{contextSlug}/CreateTeamActivity", async (
    string contextSlug,
    CreateTeamActivityRequest request,
    ClaimsPrincipal user,
    CreateTeamActivityHandler handler,
    CancellationToken cancellationToken) =>
{
    if (!user.TryGetSessionUserId(out var requestingUserId))
    {
        return Results.Problem(
            title: "Korisnik nije prijavljen",
            statusCode: StatusCodes.Status401Unauthorized);
    }

    var result = await handler.HandleAsync(
        new CreateTeamActivityCommand(
            contextSlug,
            request.Name,
            request.Description,
            request.StartDate,
            request.EndDate,
            requestingUserId),
        cancellationToken);

    return result.Status switch
    {
        CreateTeamActivityStatus.Created => Results.Json(
            result.TeamActivity,
            statusCode: StatusCodes.Status201Created),
        CreateTeamActivityStatus.ContextNotFound => Results.Problem(
            title: "Predmet ili izvođenje nije pronađeno",
            detail: result.Error,
            statusCode: StatusCodes.Status404NotFound),
        CreateTeamActivityStatus.InvalidRequest => Results.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["activity"] = new[] { result.Error ?? "Nevažeći podaci aktivnosti." }
            }),
        CreateTeamActivityStatus.Conflict => Results.Problem(
            title: "Aktivnost već postoji",
            detail: result.Error,
            statusCode: StatusCodes.Status409Conflict),
        CreateTeamActivityStatus.Forbidden => Results.Problem(
            title: "Nedovoljno ovlašćenje",
            detail: result.Error,
            statusCode: StatusCodes.Status403Forbidden),
        CreateTeamActivityStatus.Canceled => Results.StatusCode(StatusCodes.Status499ClientClosedRequest),
        _ => Results.Problem(statusCode: StatusCodes.Status500InternalServerError)
    };
}).RequireAuthorization(SessionOnlyPolicy);

app.MapGet("/ListTeamActivities", async (
    ListTeamActivitiesHandler handler,
    CancellationToken cancellationToken) =>
{
    var result = await handler.HandleAsync(cancellationToken);

    return result.IsSuccess
        ? Results.Ok(result.Activities)
        : Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
}).RequireAuthorization(SessionOnlyPolicy);

// ST-021 (kontrola pristupa): predstavnik tima zatvara tim samo za pozvane studente
// ili ga ponovo otvara. Identitet dolazi isključivo iz sesije (US-7.5), a ne iz
// zaglavlja koje klijent bira.
app.MapPut("/teams/{teamId:guid}/invite-only", async (
    Guid teamId,
    ClaimsPrincipal user,
    SetTeamInviteOnlyRequest request,
    SetTeamInviteOnlyHandler handler,
    CancellationToken cancellationToken) =>
{
    if (!user.TryGetSessionUserId(out var studentId))
    {
        return Results.Problem(
            title: "Korisnik nije prijavljen",
            statusCode: StatusCodes.Status401Unauthorized);
    }

    if (request.InviteOnly is null)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["inviteOnly"] = new[] { "Vrednost inviteOnly je obavezna." }
        });
    }

    var result = await handler.HandleAsync(
        new SetTeamInviteOnlyCommand(teamId, studentId, request.InviteOnly.Value),
        cancellationToken);

    return result.Status switch
    {
        SetTeamInviteOnlyStatus.Updated => Results.Ok(new { teamId, inviteOnly = result.InviteOnly }),
        SetTeamInviteOnlyStatus.TeamNotFound => Results.Problem(
            title: "Tim nije pronađen",
            detail: result.Error,
            statusCode: StatusCodes.Status404NotFound),
        SetTeamInviteOnlyStatus.Forbidden => Results.Problem(
            title: "Nedovoljno ovlašćenje",
            detail: result.Error,
            statusCode: StatusCodes.Status403Forbidden),
        SetTeamInviteOnlyStatus.Conflict => Results.Problem(
            title: "Tim je u međuvremenu izmenjen",
            detail: result.Error,
            statusCode: StatusCodes.Status409Conflict),
        _ => Results.Problem(statusCode: StatusCodes.Status500InternalServerError)
    };
}).RequireAuthorization(SessionOnlyPolicy);

// ST-022 (podnošenje zahteva za projektnu temu): predstavnik tima podnosi zahtev
// za izradu projektne teme u okviru projektne aktivnosti. Identitet dolazi iz sesije (US-7.5).
app.MapPost("/teams/{teamId:guid}/topic-requests", async (
    Guid teamId,
    ClaimsPrincipal user,
    SubmitProjectTopicRequest request,
    SubmitProjectTopicRequestHandler handler,
    CancellationToken cancellationToken) =>
{
    if (!user.TryGetSessionUserId(out var studentId))
    {
        return Results.Problem(
            title: "Korisnik nije prijavljen",
            statusCode: StatusCodes.Status401Unauthorized);
    }

    if (request.ProjectTopicId is null || request.ProjectTopicId == Guid.Empty)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["projectTopicId"] = new[] { "Identifikator projektne teme je obavezan." }
        });
    }

    var result = await handler.HandleAsync(
        new SubmitProjectTopicRequestCommand(teamId, request.ProjectTopicId.Value, studentId),
        cancellationToken);

    return result.Status switch
    {
        SubmitProjectTopicRequestStatus.Submitted => Results.Json(
            result.Request,
            statusCode: StatusCodes.Status201Created),
        SubmitProjectTopicRequestStatus.TeamNotFound => Results.Problem(
            title: "Tim nije pronađen",
            detail: result.Error,
            statusCode: StatusCodes.Status404NotFound),
        SubmitProjectTopicRequestStatus.TopicNotFound => Results.Problem(
            title: "Projektna tema nije pronađena",
            detail: result.Error,
            statusCode: StatusCodes.Status404NotFound),
        SubmitProjectTopicRequestStatus.Forbidden => Results.Problem(
            title: "Nedovoljno ovlašćenje",
            detail: result.Error,
            statusCode: StatusCodes.Status403Forbidden),
        SubmitProjectTopicRequestStatus.InvalidRequest => Results.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["topicRequest"] = new[] { result.Error ?? "Nevažeći podaci zahteva." }
            }),
        SubmitProjectTopicRequestStatus.TopicActivityMismatch or
        SubmitProjectTopicRequestStatus.DuplicatePendingRequest or
        SubmitProjectTopicRequestStatus.TeamAlreadyHasApprovedTopic => Results.Problem(
            title: "Zahtev za projektnu temu ne može biti podnet",
            detail: result.Error,
            statusCode: StatusCodes.Status409Conflict),
        SubmitProjectTopicRequestStatus.Canceled => Results.StatusCode(StatusCodes.Status499ClientClosedRequest),
        _ => Results.Problem(statusCode: StatusCodes.Status500InternalServerError)
    };
}).RequireAuthorization(SessionOnlyPolicy);

app.MapGet("/courses/{id:guid}", async (
    Guid id,
    GetCourseHandler handler,
    CancellationToken cancellationToken) =>
{
    var course = await handler.HandleAsync(id, cancellationToken);

    return course is null
        ? Results.NotFound(new { error = "Predmet ne postoji." })
        : Results.Ok(course);
});


// ST-007: endpointi početnog pregleda (US-7.1, 7.2, 7.4, 7.5, 7.6, 7.10) su u src/Api/Home/HomeEndpoints.cs.
app.MapHomeEndpoints();


// ST-009: endpointi za nastavne materijale i priloge (src/Api/Materials/MaterialEndpoints.cs).
app.MapMaterialEndpoints();

// ST-022: prihvatanje i odbijanje zahteva timova za projektnu temu.
app.MapProjectTopicRequestReviewEndpoints();

if (DemoAuthHandler.IsAllowedEnvironment(app.Environment) &&
    app.Configuration.GetValue<bool>("DemoSubmissions"))
{
    var demoSubmission = SubmissionDemoData.CreateSubmission();
    var seeded = demoSubmission.IsSuccess
        ? await app.Services.GetRequiredService<ISubmissionRepository>().AddAsync(demoSubmission.Value)
        : Domain.Results.Result.Failure(demoSubmission.Error);

    if (!seeded.IsSuccess)
        app.Logger.LogError("Demo predaja nije sačuvana ({Code}). {Message}", seeded.Error.Code, seeded.Error.Message);
}

app.Run();


// US-7.5: omogućava HTTP testove preko WebApplicationFactory<Program>.
public partial class Program { }

file sealed class SessionAssignmentOfferingAccess(IStaffOfferingsReader staffOfferings) : IOfferingAccessReader
{
    public async Task<bool> IsTeacherOfOfferingAsync(Guid teacherId, Guid offeringId)
    {
        var offerings = await staffOfferings.ListActiveForUserAsync(teacherId);
        return offerings.Any(offering => offering.OfferingId == offeringId &&
            (offering.Role == Responsibility.ResponsibleTeacher || offering.Role == Responsibility.Teacher));
    }
}
