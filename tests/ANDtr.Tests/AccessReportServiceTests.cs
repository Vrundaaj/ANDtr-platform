// FILE: AccessReportServiceTests.cs (TEST). Tests the Excel and PDF reports.
// Each test has three steps: prepare the data, do the action, check the result with Assert.
using System.Text;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using ANDtr.Web.Services;
using ClosedXML.Excel;

namespace ANDtr.Tests;

// Unit tests for the exported user access report (Excel and PDF).
public sealed class AccessReportServiceTests
{
    private readonly AccessReportService _service = new();

    // Test: Build Excel / Writes One Row Per User Under A Header.
    [Fact]
    public void BuildExcel_WritesOneRowPerUserUnderAHeader()
    {
        using var workbook = new XLWorkbook(new MemoryStream(_service.BuildExcel(SampleReport())));

        var sheet = workbook.Worksheet("Users");
        Assert.Equal("Name", sheet.Cell(1, 1).GetString());
        Assert.Equal("Ana Ruiz", sheet.Cell(2, 1).GetString());
        Assert.Equal("Customer", sheet.Cell(2, 3).GetString());
        Assert.Equal("MedCare Ltd", sheet.Cell(2, 4).GetString());
        Assert.Equal("Inactive", sheet.Cell(3, 5).GetString());
        Assert.Equal("Never", sheet.Cell(3, 7).GetString());
        Assert.True(sheet.Cell(4, 1).IsEmpty());
    }

    // Test: Build Excel / Deleted User / Shows Deleted Status.
    [Fact]
    public void BuildExcel_DeletedUser_ShowsDeletedStatus()
    {
        var report = SampleReport();
        report.Users[1].DeletedAt = new DateTime(2026, 10, 28, 9, 0, 0, DateTimeKind.Utc);

        using var workbook = new XLWorkbook(new MemoryStream(_service.BuildExcel(report)));

        Assert.Equal("Deleted", workbook.Worksheet("Users").Cell(3, 5).GetString());
    }

    // Test: Build Excel / Summary Sheet Shows Filters And Totals.
    [Fact]
    public void BuildExcel_SummarySheetShowsFiltersAndTotals()
    {
        using var workbook = new XLWorkbook(new MemoryStream(_service.BuildExcel(SampleReport())));

        var summary = workbook.Worksheet("Summary");
        Assert.Equal("Role: Customer", summary.Cell(4, 2).GetString());
        Assert.Equal(2, summary.Cell(6, 2).GetValue<int>());
    }

    // Test: Build Pdf / Returns A Pdf Document.
    [Fact]
    public void BuildPdf_ReturnsAPdfDocument()
    {
        var pdf = _service.BuildPdf(SampleReport());

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.True(pdf.Length > 1000);
    }

    // Test: Build Pdf / With No Users / Still Builds.
    [Fact]
    public void BuildPdf_WithNoUsers_StillBuilds()
    {
        var report = SampleReport();
        report.Users.Clear();

        Assert.Equal("%PDF", Encoding.ASCII.GetString(_service.BuildPdf(report), 0, 4));
    }

    private static AccessReport SampleReport() => new()
    {
        GeneratedAt = new DateTime(2026, 10, 21, 9, 30, 0, DateTimeKind.Utc),
        GeneratedBy = "admin@andtr.com",
        Filters = "Role: Customer",
        Stats = new UserStats { Total = 2, Active = 1, Inactive = 1 },
        Users =
        [
            new UserListItem
            {
                FullName = "Ana Ruiz", Email = "ana@medcare.co.uk", Role = Roles.Customer, Organisation = "MedCare Ltd",
                IsActive = true, LastLoginAt = new DateTime(2026, 10, 20, 8, 0, 0, DateTimeKind.Utc),
            },
            new UserListItem
            {
                FullName = "Sam Lee", Email = "sam@healthplus.com", Role = Roles.Customer, Organisation = "HealthPlus",
                IsActive = false,
            },
        ],
    };
}
