// FILE: Notice.cs (DATABASE TABLE). One FDA recall notice from the Excel dataset.
namespace ANDtr.Web.Models;

public class Notice
{
    // Unique number (primary key).
    public int Id { get; set; }

    // FDA code for the type of product, then the name of that type.
    public string ProductCode { get; set; } = string.Empty;

    public string ProductCodeName { get; set; } = string.Empty;

    // The FDA regulation number.
    public string RegulationNumber { get; set; } = string.Empty;

    // Link to the notice on the web.
    public string WebAddress { get; set; } = string.Empty;

    // The FDA recall number.
    public string RecallNumber { get; set; } = string.Empty;

    // Description of the product.
    public string ProductDescription { get; set; } = string.Empty;

    // Brand name, if there is one.
    public string? TradeName { get; set; }

    // How serious the recall is: 1 is the most serious.
    public int RecallClass { get; set; }

    // Dates: when classified, posted online, and ended.
    public DateOnly CenterClassificationDate { get; set; }

    public DateOnly? PostedInternetDate { get; set; }

    public DateOnly? TerminationDate { get; set; }

    // FDA number for the company's site.
    public string? FeiNumber { get; set; }

    // The company.
    public string FirmName { get; set; } = string.Empty;

    // Why the product was recalled.
    public string ManufacturerRecallReason { get; set; } = string.Empty;

    // The reviews that include this notice.
    public ICollection<ReviewNotice> ReviewNotices { get; set; } = [];
}
