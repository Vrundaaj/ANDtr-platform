using ANDtr.Web.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ANDtr.Web.Helpers;

// Builds the users export as a printable A4 report. Holds the same rows and columns as the CSV.
public static class UserPdf
{
    // Colours match the site theme in wwwroot/css/site.css.
    private const string Navy = "#21162a";
    private const string Purple = "#bf4a85";
    private const string PurpleDark = "#8a2454";
    private const string Muted = "#5d5266";
    private const string Border = "#efe2e8";
    private const string StripeBg = "#fdf5f8";
    private const string Green = "#1f8a4c";
    private const string Red = "#c0392b";
    private const string Amber = "#a86412";
    private const string Grey = "#6e6370";

    static UserPdf()
    {
        // Free for this project under the QuestPDF Community licence.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static string StatusOf(UserListItem user) =>
        user.IsDeleted ? "Deleted" : user.IsLocked ? "Locked out" : user.IsActive ? "Active" : "Inactive";

    public static byte[] Build(IReadOnlyList<UserListItem> users, UserListViewModel filter, string? exportedBy, DateTime generatedAtUtc)
    {
        var filters = DescribeFilters(filter);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(32);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor(Navy));

                page.Header().Element(header => ComposeHeader(header, users.Count, filters, exportedBy, generatedAtUtc));
                page.Content().PaddingTop(14).Element(content => ComposeTable(content, users));
                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, int count, string filters, string? exportedBy, DateTime generatedAtUtc)
    {
        container.Column(column =>
        {
            column.Item().Row(row =>
            {
                row.RelativeItem().Column(title =>
                {
                    title.Item().Text("ANDtr").FontSize(10).SemiBold().FontColor(Purple).LetterSpacing(0.15f);
                    title.Item().Text("Users report").FontSize(20).Bold().FontColor(Navy);
                });

                row.ConstantItem(110).AlignRight().AlignMiddle()
                    .Background(Purple).PaddingVertical(8).PaddingHorizontal(12)
                    .Column(badge =>
                    {
                        badge.Item().AlignCenter().Text(count.ToString()).FontSize(18).Bold().FontColor(Colors.White);
                        badge.Item().AlignCenter().Text(count == 1 ? "user" : "users").FontSize(8).FontColor(Colors.White);
                    });
            });

            column.Item().PaddingTop(8).Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(8.5f).FontColor(Muted));
                text.Span("Generated ").SemiBold();
                text.Span($"{generatedAtUtc:d MMM yyyy, HH:mm} UTC");
                if (!string.IsNullOrWhiteSpace(exportedBy))
                {
                    text.Span("   ·   Exported by ").SemiBold();
                    text.Span(exportedBy);
                }

                text.Span("   ·   Filters ").SemiBold();
                text.Span(filters);
            });

            column.Item().PaddingTop(10).LineHorizontal(2).LineColor(Purple);
        });
    }

    private static void ComposeTable(IContainer container, IReadOnlyList<UserListItem> users)
    {
        if (users.Count == 0)
        {
            container.PaddingTop(40).AlignCenter()
                .Text("No users match the selected filters.").FontSize(11).Italic().FontColor(Muted);
            return;
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);   // Name
                columns.RelativeColumn(4);   // Email
                columns.RelativeColumn(2);   // Role
                columns.RelativeColumn(3);   // Organisation
                columns.RelativeColumn(2);   // Status
                columns.RelativeColumn(2.4f); // Last login
            });

            table.Header(header =>
            {
                foreach (var title in new[] { "Name", "Email", "Role", "Organisation", "Status", "Last login (UTC)" })
                {
                    header.Cell().Background(Navy).PaddingVertical(7).PaddingHorizontal(8)
                        .Text(title).FontSize(8.5f).SemiBold().FontColor(Colors.White);
                }
            });

            for (var i = 0; i < users.Count; i++)
            {
                var user = users[i];
                var background = i % 2 == 0 ? "#ffffff" : StripeBg;

                IContainer Cell(IContainer cell) => cell.Background(background)
                    .BorderBottom(0.75f).BorderColor(Border)
                    .PaddingVertical(6).PaddingHorizontal(8).AlignMiddle();

                table.Cell().Element(Cell).Text(user.FullName).SemiBold();
                table.Cell().Element(Cell).Text(user.Email).FontColor(Muted);
                table.Cell().Element(Cell).Text(user.Role ?? "—");
                table.Cell().Element(Cell).Text(string.IsNullOrEmpty(user.Organisation) ? "—" : user.Organisation);
                table.Cell().Element(Cell).Element(c => StatusPill(c, StatusOf(user)));
                table.Cell().Element(Cell).Text(user.LastLoginAt?.ToString("yyyy-MM-dd HH:mm") ?? "Never")
                    .FontColor(user.LastLoginAt is null ? Grey : Navy);
            }
        });
    }

    private static void StatusPill(IContainer container, string status)
    {
        var colour = status switch
        {
            "Active" => Green,
            "Locked out" => Amber,
            "Deleted" => Red,
            _ => Grey,
        };

        container.AlignLeft().Border(1).BorderColor(colour).CornerRadius(8)
            .PaddingVertical(1.5f).PaddingHorizontal(7)
            .Text(status).FontSize(7.5f).SemiBold().FontColor(colour);
    }

    private static void ComposeFooter(IContainer container)
    {
        container.PaddingTop(8).BorderTop(0.75f).BorderColor(Border).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text("ANDtr · Confidential — for internal use only").FontSize(7.5f).FontColor(Muted);
            row.RelativeItem().AlignRight().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(PurpleDark));
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        });
    }

    private static string DescribeFilters(UserListViewModel filter)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            parts.Add($"search “{filter.Search.Trim()}”");
        }

        if (!string.IsNullOrWhiteSpace(filter.Role))
        {
            parts.Add($"role {filter.Role}");
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            parts.Add($"status {filter.Status}");
        }

        if (filter.OrganisationId is not null)
        {
            parts.Add($"organisation {filter.OrganisationName ?? $"#{filter.OrganisationId}"}");
        }

        return parts.Count == 0 ? "none (all users)" : string.Join(", ", parts);
    }
}
