using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Text;

namespace CinemaTicketingSystem.Models;

// ============================================================================
// Module 2: export the admin / member list as PDF or CSV
// ============================================================================

public record UserExportRow(
    int Id, string Name, string Email, string? Phone,
    string Role, string Status, string Verified, DateTime Created);

public static class UserExport
{
    static readonly string[] Headers = ["ID", "Name", "Email", "Phone", "Role", "Status", "Email Verified", "Created"];

    public static (byte[] Bytes, string ContentType, string Extension) Build(string format, string title, string filterText, List<UserExportRow> rows)
    {
        return format switch
        {
            "pdf"  => (Pdf(title, filterText, rows), "application/pdf", "pdf"),
            _      => (Csv(rows), "text/csv", "csv"),
        };
    }

    // ------------------------------------------------------------------------
    // CSV
    // ------------------------------------------------------------------------
    static byte[] Csv(List<UserExportRow> rows)
    {
        // Cells starting with = + - @ would be run as formulas by Excel -> prefix with '
        static string Cell(string? s)
        {
            s ??= "";
            if (s.Length > 0 && "=+-@".Contains(s[0])) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        // Excel would turn 0121234567 into 1.21E+08, so write digits as ="0121234567" (text).
        // Only digits / + - space are allowed inside, so this cannot carry a formula.
        static string Phone(string? s) =>
            string.IsNullOrEmpty(s) ? "" :
            s.All(c => char.IsAsciiDigit(c) || c is '+' or '-' or ' ') ? $"=\"{s}\"" : Cell(s);

        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Headers));

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",", r.Id, Cell(r.Name), Cell(r.Email), Phone(r.Phone), r.Role, r.Status, r.Verified,
                                      // ="..." makes Excel treat the date as text, so a narrow column shows
                                      // the text instead of "#######".
                                      $"=\"{r.Created:yyyy-MM-dd HH:mm}\""));
        }

        // UTF-8 with BOM so Excel shows non-English names correctly
        return new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    // ------------------------------------------------------------------------
    // PDF
    // ------------------------------------------------------------------------

    // Lato first, then whichever of these fonts are installed (a family that is not installed would
    // stop the export, so only the existing ones are used): Chinese, Tamil/Indic, Japanese, Korean...
    static string[] FontFamilies()
    {
        string[] wanted = ["Microsoft YaHei", "Nirmala UI", "Yu Gothic", "Malgun Gothic", "Segoe UI", "Arial Unicode MS",
                           "Noto Sans CJK SC", "PingFang SC", "Arial"];

        var installed = QuestPDF.Drawing.FontManager.GetSystemFonts().Select(f => f.FamilyName).ToHashSet();
        return ["Lato", .. wanted.Where(installed.Contains)];
    }
    static byte[] Pdf(string title, string filterText, List<UserExportRow> rows)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        // Names can be Chinese / Tamil / etc. The bundled font (Lato) is Latin only, so also use the
        // fonts installed on the machine. A glyph that is still missing shows as a blank box instead of
        // crashing the whole export.
        QuestPDF.Settings.UseSystemFonts = true;
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(30);
                page.DefaultTextStyle(t => t.FontSize(9).FontFamily(FontFamilies()));

                page.Header().PaddingBottom(10).Column(col =>
                {
                    col.Item().Text($"CineHub - {title}").FontSize(16).Bold().FontColor(Colors.Red.Darken2);
                    col.Item().Text($"Generated {DateTime.Now:dd MMM yyyy HH:mm}  |  {rows.Count} record(s)" +
                                    (filterText == "" ? "" : $"  |  {filterText}")).FontColor(Colors.Grey.Darken1);
                });

                page.Content().Table(t =>
                {
                    t.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(30);    // ID
                        c.RelativeColumn(2);     // Name
                        c.RelativeColumn(3);     // Email
                        c.RelativeColumn(2);     // Phone
                        c.ConstantColumn(50);    // Role
                        c.ConstantColumn(50);    // Status
                        c.ConstantColumn(60);    // Verified
                        c.RelativeColumn(2);     // Created
                    });

                    t.Header(h =>
                    {
                        foreach (var text in Headers)
                        {
                            h.Cell().Background(Colors.Red.Darken2).Padding(4).Text(text).FontColor(Colors.White).Bold();
                        }
                    });

                    foreach (var (r, i) in rows.Select((r, i) => (r, i)))
                    {
                        var bg = i % 2 == 0 ? Colors.White : Colors.Grey.Lighten4;

                        foreach (var text in new[] { r.Id.ToString(), r.Name, r.Email, r.Phone ?? "", r.Role, r.Status, r.Verified,
                                                     r.Created.ToString("dd MMM yyyy HH:mm") })
                        {
                            t.Cell().Background(bg).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(text);
                        }
                    }
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
    }
}
