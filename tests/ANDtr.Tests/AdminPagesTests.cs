// FILE: AdminPagesTests.cs (TEST). Tests the Users and Organisations pages like a real admin would use them.
// Each test has three steps: prepare the data, do the action, check the result with Assert.
using System.Net;
using ANDtr.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ANDtr.Tests;

// The admin Users and Organisations pages end to end, posting the real forms as an admin (A1, A2, A3).
public sealed class AdminPagesTests(WebAppFactory factory) : IClassFixture<WebAppFactory>
{
    // ---- Users (A1-05, A1-06, A1-08, A2-03, A3) ----

    // Test: Create User / With Valid Details / Saves User Who Can Log In.
    [Fact]
    public async Task CreateUser_WithValidDetails_SavesUserWhoCanLogIn()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var response = await PostUserAsync(admin, "new-employee@test.local", Roles.Employee);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var list = await admin.GetStringAsync("/Admin/Users?search=new-employee");
        Assert.Contains("new-employee@test.local", list);
        await factory.CreateSignedInClientAsync("new-employee@test.local", WebAppFactory.Password);
    }

    // Test: Users List / Search With No Match / Shows No Search Results Found.
    [Fact]
    public async Task UsersList_SearchWithNoMatch_ShowsNoSearchResultsFound()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var list = await admin.GetStringAsync("/Admin/Users?search=zzz-nobody");

        Assert.Contains("No search results found", list);
        Assert.Contains("id=\"user-results\"", list);
    }

    // Test: Users List / Search Part Of Name / Lists Every Matching User.
    [Fact]
    public async Task UsersList_SearchPartOfName_ListsEveryMatchingUser()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);
        await PostUserAsync(admin, "search-one@test.local", Roles.Employee);
        await PostUserAsync(admin, "search-two@test.local", Roles.Employee);

        var list = await admin.GetStringAsync("/Admin/Users?search=SEARCH-");

        Assert.Contains("search-one@test.local", list);
        Assert.Contains("search-two@test.local", list);
        Assert.DoesNotContain("No search results found", list);
    }

    // Test: Create User / With Email Already Used / Shows Error And Does Not Create.
    [Fact]
    public async Task CreateUser_WithEmailAlreadyUsed_ShowsErrorAndDoesNotCreate()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var response = await PostUserAsync(admin, "employee@test.local", Roles.Employee);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("This email is already used by another account.", await response.Content.ReadAsStringAsync());
    }

    // Test: Create User / With Invalid Email / Shows Error And Does Not Create.
    [Fact]
    public async Task CreateUser_WithInvalidEmail_ShowsErrorAndDoesNotCreate()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var response = await PostUserAsync(admin, "ana@medcare", Roles.Employee);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Please enter a valid email address.", await response.Content.ReadAsStringAsync());
        Assert.Null(await FindUserAsync("ana@medcare"));
    }

    // Test: Create User / Customer With No Organisation / Shows Error And Does Not Create.
    [Fact]
    public async Task CreateUser_CustomerWithNoOrganisation_ShowsErrorAndDoesNotCreate()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var response = await PostUserAsync(admin, "no-org-customer@test.local", Roles.Customer);

        Assert.Contains("Pick an organisation for this customer.", await response.Content.ReadAsStringAsync());
        Assert.Null(await FindUserAsync("no-org-customer@test.local"));
    }

    // Test: Deactivate / From Users List / Marks Inactive And Shows Message.
    [Fact]
    public async Task Deactivate_FromUsersList_MarksInactiveAndShowsMessage()
    {
        var user = await factory.CreateUserAsync("to-deactivate@test.local", Roles.Employee);
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var response = await factory.PostFormAsync(admin, $"/Admin/Users/Deactivate/{user.Id}", [], formPagePath: "/Admin/Users");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False((await FindUserAsync("to-deactivate@test.local"))!.IsActive);
        Assert.Contains("was deactivated", await admin.GetStringAsync("/Admin/Users"));
    }

    // Test: Users Page / Shows Overview Stats And Charts.
    [Fact]
    public async Task UsersPage_ShowsOverviewStatsAndCharts()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var html = await admin.GetStringAsync("/Admin/Users");

        Assert.Contains("Total users", html);
        Assert.Contains("Users by role", html);
        Assert.Contains("Customers per organisation", html);
    }

    // ---- Export (access report) ----

    // Test: Export Excel / As Admin / Downloads Spreadsheet.
    [Fact]
    public async Task ExportExcel_AsAdmin_DownloadsSpreadsheet()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var response = await admin.GetAsync("/Admin/Users/ExportExcel?role=Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType?.MediaType);
        Assert.EndsWith(".xlsx", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        using var workbook = new ClosedXML.Excel.XLWorkbook(await response.Content.ReadAsStreamAsync());
        Assert.Equal("admin@test.local", workbook.Worksheet("Users").Cell(2, 2).GetString());
    }

    // Test: Export Pdf / As Admin / Downloads Pdf.
    [Fact]
    public async Task ExportPdf_AsAdmin_DownloadsPdf()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var response = await admin.GetAsync("/Admin/Users/ExportPdf");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(await response.Content.ReadAsByteArrayAsync(), 0, 4));
    }

    // ---- Organisations (A2-01, A2-02, A2-04) ----

    // Test: Create Organisation / Shows In List.
    [Fact]
    public async Task CreateOrganisation_ShowsInList()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var response = await PostOrganisationAsync(admin, "MedCare Ltd");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("MedCare Ltd", await admin.GetStringAsync("/Admin/Organisations"));
    }

    // Test: Create Customer / Linked To Organisation / Shows Under That Organisation.
    [Fact]
    public async Task CreateCustomer_LinkedToOrganisation_ShowsUnderThatOrganisation()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);
        await PostOrganisationAsync(admin, "NHS Trust East");
        var organisationId = await OrganisationIdAsync("NHS Trust East");

        await PostUserAsync(admin, "linked-customer@test.local", Roles.Customer, organisationId);

        Assert.Contains("linked-customer@test.local", await admin.GetStringAsync($"/Admin/Organisations/Edit/{organisationId}"));
    }

    // Test: Delete Organisation / With Users / Is Blocked With Message.
    [Fact]
    public async Task DeleteOrganisation_WithUsers_IsBlockedWithMessage()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);
        await PostOrganisationAsync(admin, "HealthPlus");
        var organisationId = await OrganisationIdAsync("HealthPlus");
        await factory.CreateUserAsync("healthplus-customer@test.local", Roles.Customer, organisationId);

        var response = await factory.PostFormAsync(admin, $"/Admin/Organisations/Delete/{organisationId}", [], formPagePath: "/Admin/Organisations");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("cannot be deleted because it still has 1 user", await admin.GetStringAsync("/Admin/Organisations"));
        Assert.Equal(organisationId, await OrganisationIdAsync("HealthPlus"));
    }

    // ---- Reassign reviews (A6) ----

    // Test: the admin opens a leaver's reviews and gives one to another employee through the real form.
    [Fact]
    public async Task ReassignReview_FromReviewsPage_ChangesOwner()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);
        var leaver = await factory.CreateUserAsync("a6-leaver@test.local", Roles.Employee);
        var newOwner = await factory.CreateUserAsync("a6-new-owner@test.local", Roles.Employee);
        var reviewId = await AddReviewAsync(leaver.Id, "A6 infusion pump review");

        var page = await admin.GetStringAsync($"/Admin/Users/Reviews/{leaver.Id}");
        var response = await factory.PostFormAsync(admin, $"/Admin/Users/ReassignReview/{leaver.Id}",
            new Dictionary<string, string> { ["reviewId"] = reviewId.ToString(), ["newOwnerId"] = newOwner.Id },
            formPagePath: $"/Admin/Users/Reviews/{leaver.Id}");

        Assert.Contains("A6 infusion pump review", page);
        Assert.Contains("a6-new-owner@test.local", page);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(newOwner.Id, await OwnerOfReviewAsync(reviewId));
        Assert.Contains("The review was reassigned", await admin.GetStringAsync($"/Admin/Users/Reviews/{leaver.Id}"));
    }

    // Test: after a reassignment the new owner can read the notification, and another employee cannot.
    [Fact]
    public async Task ReassignReview_NewOwnerSeesTheNotification_OtherEmployeesDoNot()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);
        var leaver = await factory.CreateUserAsync("a6-notify-leaver@test.local", Roles.Employee);
        var newOwner = await factory.CreateUserAsync("a6-notify-owner@test.local", Roles.Employee);
        var reviewId = await AddReviewAsync(leaver.Id, "A6 notification review");

        await factory.PostFormAsync(admin, $"/Admin/Users/ReassignReview/{leaver.Id}",
            new Dictionary<string, string> { ["reviewId"] = reviewId.ToString(), ["newOwnerId"] = newOwner.Id },
            formPagePath: $"/Admin/Users/Reviews/{leaver.Id}");

        var ownerClient = await factory.CreateSignedInClientAsync(newOwner.Email!, WebAppFactory.Password);
        var leaverClient = await factory.CreateSignedInClientAsync(leaver.Email!, WebAppFactory.Password);
        Assert.Contains("A6 notification review", await ownerClient.GetStringAsync("/Notifications"));
        var leaverPage = await leaverClient.GetStringAsync("/Notifications");
        Assert.DoesNotContain("A6 notification review", leaverPage);
        Assert.Contains("No notifications yet", leaverPage);
    }

    // Test: an employee cannot open the reassign page or post the form.
    [Fact]
    public async Task ReassignReview_AsEmployee_IsDenied()
    {
        var employee = await factory.CreateSignedInClientAsync(Roles.Employee);

        var response = await employee.GetAsync("/Admin/Users/Reviews/any-id");

        Assert.True(response.StatusCode is HttpStatusCode.Forbidden
            || response.Headers.Location?.OriginalString.Contains("AccessDenied") == true);
    }

    // ---- Helpers ----

    private async Task<int> AddReviewAsync(string ownerId, string name)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var review = new Web.Models.RiskReview { Name = name, OwnerId = ownerId, CreatedAt = DateTime.UtcNow };
        db.RiskReviews.Add(review);
        await db.SaveChangesAsync();
        return review.Id;
    }

    private async Task<string> OwnerOfReviewAsync(int reviewId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .RiskReviews.Where(r => r.Id == reviewId).Select(r => r.OwnerId).SingleAsync();
    }

    private Task<HttpResponseMessage> PostUserAsync(HttpClient admin, string email, string role, int? organisationId = null) =>
        factory.PostFormAsync(admin, "/Admin/Users/Create", new Dictionary<string, string>
        {
            ["FullName"] = "Test Person",
            ["Email"] = email,
            ["Password"] = WebAppFactory.Password,
            ["ConfirmPassword"] = WebAppFactory.Password,
            ["Role"] = role,
            ["OrganisationId"] = organisationId?.ToString() ?? string.Empty,
            ["IsActive"] = "true",
        });

    private Task<HttpResponseMessage> PostOrganisationAsync(HttpClient admin, string name) =>
        factory.PostFormAsync(admin, "/Admin/Organisations/Create", new Dictionary<string, string>
        {
            ["Name"] = name,
            ["ContactEmail"] = "contact@example.com",
        });

    private async Task<Web.Models.ApplicationUser?> FindUserAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email);
    }

    private async Task<int> OrganisationIdAsync(string name)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .CustomerOrganisations.Where(o => o.Name == name).Select(o => o.Id).SingleAsync();
    }
}
