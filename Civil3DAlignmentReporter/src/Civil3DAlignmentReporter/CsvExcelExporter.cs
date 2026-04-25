using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;

namespace Civil3DAlignmentReporter;

public sealed class ExcelReportExporter
{
    public void Export(string outputPath, AlignmentReportDocument report)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("An output path is required.", nameof(outputPath));
        }

        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var extension = Path.GetExtension(outputPath);
        if (string.Equals(extension, ".csv", StringComparison.OrdinalIgnoreCase))
        {
            ExportCsv(outputPath, report);
            return;
        }

        ExportSpreadsheetXml(outputPath, report);
    }

    private static void ExportSpreadsheetXml(string outputPath, AlignmentReportDocument report)
    {
        var selectedColumns = report.Options.SelectedColumns.Count > 0
            ? report.Options.SelectedColumns
            : ReportColumnCatalog.DefaultColumns;

        var builder = new StringBuilder();
        builder.AppendLine("<?xml version=\"1.0\"?>");
        builder.AppendLine("<?mso-application progid=\"Excel.Sheet\"?>");
        builder.AppendLine("<Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\"");
        builder.AppendLine(" xmlns:o=\"urn:schemas-microsoft-com:office:office\"");
        builder.AppendLine(" xmlns:x=\"urn:schemas-microsoft-com:office:excel\"");
        builder.AppendLine(" xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\">");
        builder.AppendLine(" <Styles>");
        builder.AppendLine("  <Style ss:ID=\"Header\"><Font ss:Bold=\"1\"/><Interior ss:Color=\"#D9EAF7\" ss:Pattern=\"Solid\"/></Style>");
        builder.AppendLine("  <Style ss:ID=\"SubHeader\"><Font ss:Bold=\"1\"/></Style>");
        builder.AppendLine(" </Styles>");
        builder.AppendLine(" <Worksheet ss:Name=\"Summary\">");
        builder.AppendLine("  <Table>");
        AppendWorkbookRow(builder, "Alignment Report", string.Empty, "Header");
        AppendWorkbookRow(builder, "Name", report.Header.Name);
        AppendWorkbookRow(builder, "Description", report.Header.Description);
        AppendWorkbookRow(builder, "Site", report.Header.SiteName);
        AppendWorkbookRow(builder, "Style", report.Header.StyleName);
        AppendWorkbookRow(builder, "Start Station", ReportFormatting.FormatNumber(report.Header.StartingStation));
        AppendWorkbookRow(builder, "End Station", ReportFormatting.FormatNumber(report.Header.EndingStation));
        AppendWorkbookRow(builder, "Length", ReportFormatting.FormatNumber(report.Header.Length));
        AppendWorkbookRow(builder, "Entity Count", report.Header.EntityCount.ToString(CultureInfo.InvariantCulture));
        AppendWorkbookRow(
            builder,
            "Included Geometry",
            string.Join(", ", report.Options.IncludedGeometryKinds.Select(kind => kind.ToString())));
        AppendWorkbookRow(builder, "Generated UTC", report.GeneratedOnUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        builder.AppendLine("  </Table>");
        builder.AppendLine(" </Worksheet>");

        builder.AppendLine(" <Worksheet ss:Name=\"Geometry\">");
        builder.AppendLine("  <Table>");
        builder.AppendLine("   <Row>");
        foreach (var column in selectedColumns)
        {
            AppendWorkbookCell(builder, ReportColumnCatalog.GetDisplayName(column), "String", "Header");
        }
        builder.AppendLine("   </Row>");

        foreach (var row in report.Rows)
        {
            builder.AppendLine("   <Row>");
            foreach (var column in selectedColumns)
            {
                var value = FormatValue(ReportColumnCatalog.GetValue(row, column));
                AppendWorkbookCell(builder, value, "String");
            }

            builder.AppendLine("   </Row>");
        }

        builder.AppendLine("  </Table>");
        builder.AppendLine(" </Worksheet>");
        builder.AppendLine("</Workbook>");

        File.WriteAllText(outputPath, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static void ExportCsv(string outputPath, AlignmentReportDocument report)
    {
        var selectedColumns = report.Options.SelectedColumns.Count > 0
            ? report.Options.SelectedColumns
            : ReportColumnCatalog.DefaultColumns;

        var builder = new StringBuilder();
        builder.AppendLine("Alignment Report");
        builder.AppendLine(FormattableString.Invariant($"Name,{Escape(report.Header.Name)}"));
        builder.AppendLine(FormattableString.Invariant($"Description,{Escape(report.Header.Description)}"));
        builder.AppendLine(FormattableString.Invariant($"Site,{Escape(report.Header.SiteName)}"));
        builder.AppendLine(FormattableString.Invariant($"Style,{Escape(report.Header.StyleName)}"));
        builder.AppendLine(FormattableString.Invariant($"Start Station,{report.Header.StartingStation:0.###}"));
        builder.AppendLine(FormattableString.Invariant($"End Station,{report.Header.EndingStation:0.###}"));
        builder.AppendLine(FormattableString.Invariant($"Length,{report.Header.Length:0.###}"));
        builder.AppendLine(FormattableString.Invariant($"Entity Count,{report.Header.EntityCount}"));
        builder.AppendLine(FormattableString.Invariant($"Generated UTC,{report.GeneratedOnUtc:yyyy-MM-dd HH:mm:ss}"));
        builder.AppendLine();

        builder.AppendLine(string.Join(",", selectedColumns.Select(c => Escape(ReportColumnCatalog.GetDisplayName(c)))));

        foreach (var row in report.Rows)
        {
            var values = selectedColumns
                .Select(column => Escape(FormatValue(ReportColumnCatalog.GetValue(row, column))))
                .ToArray();
            builder.AppendLine(string.Join(",", values));
        }

        File.WriteAllText(outputPath, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static void AppendWorkbookRow(StringBuilder builder, string key, string value, string? styleId = null)
    {
        builder.AppendLine("   <Row>");
        AppendWorkbookCell(builder, key, "String", styleId);
        AppendWorkbookCell(builder, value, "String");
        builder.AppendLine("   </Row>");
    }

    private static void AppendWorkbookCell(StringBuilder builder, string value, string dataType, string? styleId = null)
    {
        builder.Append("    <Cell");
        if (!string.IsNullOrWhiteSpace(styleId))
        {
            builder.Append(" ss:StyleID=\"");
            builder.Append(EscapeXml(styleId));
            builder.Append('"');
        }

        builder.Append("><Data ss:Type=\"");
        builder.Append(dataType);
        builder.Append("\">");
        builder.Append(EscapeXml(value));
        builder.AppendLine("</Data></Cell>");
    }

    private static string FormatValue(object? value)
    {
        return value switch
        {
            null => string.Empty,
            double number => number.ToString("0.###", CultureInfo.InvariantCulture),
            float number => number.ToString("0.###", CultureInfo.InvariantCulture),
            decimal number => number.ToString("0.###", CultureInfo.InvariantCulture),
            bool boolean => boolean ? "Yes" : "No",
            bool? nullableBoolean => nullableBoolean.HasValue ? (nullableBoolean.Value ? "Yes" : "No") : string.Empty,
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
        };
    }

    private static string Escape(string value)
    {
        if (value.Contains('"'))
        {
            value = value.Replace("\"", "\"\"");
        }

        if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
        {
            return "\"" + value + "\"";
        }

        return value;
    }

    private static string EscapeXml(string value)
    {
        return SecurityElement.Escape(value) ?? string.Empty;
    }
}
