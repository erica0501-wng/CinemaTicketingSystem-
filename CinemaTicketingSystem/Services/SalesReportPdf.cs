using SkiaSharp;

namespace CinemaTicketingSystem.Services;

public static class SalesReportPdf
{
    private const float Width = 595;
    private const float Height = 842;
    private const float Margin = 42;

    public static byte[] Create(SalesReport report, string cinema)
    {
        using var output = new MemoryStream();
        using var pdf = SKDocument.CreatePdf(output);
        using var typeface = SKTypeface.FromFamilyName("Segoe UI");
        using var font = new SKFont(typeface, 10);
        using var paint = new SKPaint { IsAntialias = true };
        SKCanvas canvas = null!;
        float y = 0;
        int page = 0;

        void Draw(string value, float x, float baseline, float size, string color = "#202938")
        {
            font.Size = size;
            paint.Color = SKColor.Parse(color);
            canvas.DrawText(value, x, baseline, SKTextAlign.Left, font, paint);
        }

        void Rect(float x, float top, float width, float height, string color)
        {
            paint.Color = SKColor.Parse(color);
            canvas.DrawRect(x, top, width, height, paint);
        }

        void StartPage()
        {
            if (page > 0) pdf.EndPage();
            page++;
            canvas = pdf.BeginPage(Width, Height);
            Draw("CineHub Sales Report", Margin, 57, 24);
            Draw($"{report.From:dd MMM yyyy} to {report.To:dd MMM yyyy} | Page {page}", Margin, 78, 11);
            y = 98;
            foreach (var line in Wrap(cinema, font, Width - 2 * Margin))
            {
                Draw(line, Margin, y, 11);
                y += 15;
            }
            Rect(Margin, y, Width - 2 * Margin, 1, "#CBD5E1");
            y += 22;
        }

        void Section(string title, IEnumerable<(string Label, decimal Amount)> items)
        {
            var rows = items.ToList();
            var max = rows.Count == 0 ? 0 : rows.Max(row => row.Amount);
            if (y > Height - Margin - 62) StartPage();
            Draw(title, Margin, y, 16);
            y += 22;
            if (rows.Count == 0)
            {
                Draw("No payments recorded.", Margin, y, 10);
                y += 29;
                return;
            }

            foreach (var row in rows)
            {
                font.Size = 10;
                var lines = Wrap(row.Label, font, 352);
                var height = lines.Count * 13 + 16;
                if (y + height > Height - Margin)
                {
                    StartPage();
                    Draw($"{title} (continued)", Margin, y, 16);
                    y += 22;
                }

                var money = $"RM {row.Amount:N2}";
                font.Size = 10;
                Draw(money, Width - Margin - font.MeasureText(money), y, 10);
                foreach (var line in lines)
                {
                    Draw(line, Margin, y, 10);
                    y += 13;
                }
                Rect(Margin, y - 5, Width - 2 * Margin, 4, "#E2E8F0");
                if (max > 0 && row.Amount > 0)
                    Rect(Margin, y - 5, (float)(row.Amount / max) * (Width - 2 * Margin), 4, "#2563EB");
                y += 16;
            }
            y += 9;
        }

        StartPage();
        if (report.Sections.HasFlag(ReportSection.Summary))
        {
            Draw($"Gross sales: RM {report.Daily.Sum(day => day.Amount):N2} | Paid bookings: {report.Daily.Sum(day => day.Bookings)}", Margin, y, 15);
            y += 18;
            Draw("Gross sales include payments retained after cancellation.", Margin, y, 10);
            y += 27;
        }
        if (report.Sections.HasFlag(ReportSection.Monthly))
            Section("Monthly sales", report.Monthly.Select(row => ($"{row.Month:MMM yyyy} ({row.Bookings} bookings)", row.Amount)));
        if (report.Sections.HasFlag(ReportSection.Cinema))
            Section("Gross sales by cinema", report.Locations.Select(row => ($"{row.Name}, {row.State} ({row.Bookings} bookings)", row.Amount)));
        if (report.Sections.HasFlag(ReportSection.Movie))
            Section("Gross sales by movie", report.Movies.OrderByDescending(row => row.Amount)
                .Select(row => ($"{row.Title} ({row.Tickets} tickets)", row.Amount)));
        if (report.Sections.HasFlag(ReportSection.Customer))
            Section("Sales by customer", report.Customers
                .Select(row => ($"{row.Name} ({row.Email}) | {row.Bookings} paid, {row.Cancelled} cancelled", row.Amount)));
        pdf.EndPage();
        pdf.Close();
        return output.ToArray();
    }

    private static List<string> Wrap(string text, SKFont font, float width)
    {
        var lines = new List<string>();
        var remaining = text.AsSpan().Trim();
        while (!remaining.IsEmpty)
        {
            var count = remaining.Length;
            while (count > 1 && font.MeasureText(remaining[..count].ToString()) > width)
                count--;
            if (count < remaining.Length)
            {
                var space = remaining[..count].LastIndexOf(' ');
                if (space > 0) count = space;
            }
            lines.Add(remaining[..count].ToString());
            remaining = remaining[count..].TrimStart();
        }
        return lines;
    }
}
