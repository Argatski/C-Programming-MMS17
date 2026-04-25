using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;

using Autodesk.AutoCAD.DatabaseServices;

namespace Civil3DAlignmentReporter;

public enum ReportGeometryKind
{
    Line,
    Arc,
    Spiral,
}

public enum ReportColumn
{
    Sequence,
    ParentEntityType,
    GeometryType,
    StartStation,
    EndStation,
    Length,
    StartX,
    StartY,
    EndX,
    EndY,
    MidX,
    MidY,
    Radius,
    RadiusIn,
    RadiusOut,
    Delta,
    Direction,
    StartDirection,
    EndDirection,
    ChordLength,
    ChordDirection,
    PIStation,
    SPIStation,
    SpiralType,
    SpiralA,
    SpiralK,
    SpiralP,
    Clockwise,
    GroupIndex,
    GroupSubEntityIndex,
    HighestDesignSpeed,
    Notes,
}

public sealed class AlignmentSelectionItem
{
    public AlignmentSelectionItem(ObjectId alignmentId, string name, double startingStation, double endingStation)
    {
        AlignmentId = alignmentId;
        Name = name;
        StartingStation = startingStation;
        EndingStation = endingStation;
    }

    public ObjectId AlignmentId { get; }

    public string Name { get; }

    public double StartingStation { get; }

    public double EndingStation { get; }

    public override string ToString()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0} (Sta. {1:0.###} - {2:0.###})",
            Name,
            StartingStation,
            EndingStation);
    }
}

public static class ReportFormatting
{
    public static string FormatNumber(double? value)
    {
        return value.HasValue
            ? value.Value.ToString("0.###", CultureInfo.InvariantCulture)
            : string.Empty;
    }

    public static string FormatBoolean(bool? value)
    {
        return value.HasValue
            ? (value.Value ? "Yes" : "No")
            : string.Empty;
    }
}

public sealed class AlignmentReportOptions
{
    public AlignmentReportOptions(
        IEnumerable<ReportGeometryKind> includedGeometryKinds,
        IEnumerable<ReportColumn> selectedColumns)
    {
        IncludedGeometryKinds = includedGeometryKinds == null
            ? ReportColumnCatalog.DefaultGeometryKinds
            : includedGeometryKinds.Distinct().ToArray();

        SelectedColumns = selectedColumns == null
            ? ReportColumnCatalog.DefaultColumns
            : selectedColumns.Distinct().ToArray();
    }

    public IReadOnlyList<ReportGeometryKind> IncludedGeometryKinds { get; }

    public IReadOnlyList<ReportColumn> SelectedColumns { get; }
}

public sealed class AlignmentReportHeader
{
    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string SiteName { get; init; } = string.Empty;

    public string StyleName { get; init; } = string.Empty;

    public double StartingStation { get; init; }

    public double EndingStation { get; init; }

    public double Length { get; init; }

    public int EntityCount { get; init; }
}

public sealed class AlignmentGeometryRow
{
    public int Sequence { get; init; }

    public string ParentEntityType { get; init; } = string.Empty;

    public ReportGeometryKind GeometryKind { get; init; }

    public string GeometryType { get; init; } = string.Empty;

    public double? StartStation { get; init; }

    public double? EndStation { get; init; }

    public double? Length { get; init; }

    public double? StartX { get; init; }

    public double? StartY { get; init; }

    public double? EndX { get; init; }

    public double? EndY { get; init; }

    public double? MidX { get; init; }

    public double? MidY { get; init; }

    public double? Radius { get; init; }

    public double? RadiusIn { get; init; }

    public double? RadiusOut { get; init; }

    public double? Delta { get; init; }

    public double? Direction { get; init; }

    public double? StartDirection { get; init; }

    public double? EndDirection { get; init; }

    public double? ChordLength { get; init; }

    public double? ChordDirection { get; init; }

    public double? PIStation { get; init; }

    public double? SPIStation { get; init; }

    public string SpiralType { get; init; } = string.Empty;

    public double? SpiralA { get; init; }

    public double? SpiralK { get; init; }

    public double? SpiralP { get; init; }

    public bool? Clockwise { get; init; }

    public string GroupIndex { get; init; } = string.Empty;

    public string GroupSubEntityIndex { get; init; } = string.Empty;

    public double? HighestDesignSpeed { get; init; }

    public string Notes { get; init; } = string.Empty;
}

public sealed class AlignmentReportDocument
{
    public AlignmentReportDocument(
        AlignmentReportHeader header,
        IReadOnlyList<AlignmentGeometryRow> rows,
        AlignmentReportOptions options,
        DateTime generatedOnUtc)
    {
        Header = header;
        Rows = rows;
        Options = options;
        GeneratedOnUtc = generatedOnUtc;
    }

    public AlignmentReportHeader Header { get; }

    public IReadOnlyList<AlignmentGeometryRow> Rows { get; }

    public AlignmentReportOptions Options { get; }

    public DateTime GeneratedOnUtc { get; }
}

public static class ReportColumnCatalog
{
    private static readonly ReportColumn[] OrderedColumns =
    {
        ReportColumn.Sequence,
        ReportColumn.ParentEntityType,
        ReportColumn.GeometryType,
        ReportColumn.StartStation,
        ReportColumn.EndStation,
        ReportColumn.Length,
        ReportColumn.StartX,
        ReportColumn.StartY,
        ReportColumn.EndX,
        ReportColumn.EndY,
        ReportColumn.MidX,
        ReportColumn.MidY,
        ReportColumn.Radius,
        ReportColumn.RadiusIn,
        ReportColumn.RadiusOut,
        ReportColumn.Delta,
        ReportColumn.Direction,
        ReportColumn.StartDirection,
        ReportColumn.EndDirection,
        ReportColumn.ChordLength,
        ReportColumn.ChordDirection,
        ReportColumn.PIStation,
        ReportColumn.SPIStation,
        ReportColumn.SpiralType,
        ReportColumn.SpiralA,
        ReportColumn.SpiralK,
        ReportColumn.SpiralP,
        ReportColumn.Clockwise,
        ReportColumn.GroupIndex,
        ReportColumn.GroupSubEntityIndex,
        ReportColumn.HighestDesignSpeed,
        ReportColumn.Notes,
    };

    private static readonly IReadOnlyDictionary<ReportColumn, ColumnDefinition> Definitions =
        new Dictionary<ReportColumn, ColumnDefinition>
        {
            [ReportColumn.Sequence] = new("Sequence", row => row.Sequence),
            [ReportColumn.ParentEntityType] = new("Parent Entity", row => row.ParentEntityType),
            [ReportColumn.GeometryType] = new("Geometry", row => row.GeometryType),
            [ReportColumn.StartStation] = new("Start Station", row => row.StartStation),
            [ReportColumn.EndStation] = new("End Station", row => row.EndStation),
            [ReportColumn.Length] = new("Length", row => row.Length),
            [ReportColumn.StartX] = new("Start X", row => row.StartX),
            [ReportColumn.StartY] = new("Start Y", row => row.StartY),
            [ReportColumn.EndX] = new("End X", row => row.EndX),
            [ReportColumn.EndY] = new("End Y", row => row.EndY),
            [ReportColumn.MidX] = new("Mid X", row => row.MidX),
            [ReportColumn.MidY] = new("Mid Y", row => row.MidY),
            [ReportColumn.Radius] = new("Radius", row => row.Radius),
            [ReportColumn.RadiusIn] = new("Radius In", row => row.RadiusIn),
            [ReportColumn.RadiusOut] = new("Radius Out", row => row.RadiusOut),
            [ReportColumn.Delta] = new("Delta", row => row.Delta),
            [ReportColumn.Direction] = new("Direction", row => row.Direction),
            [ReportColumn.StartDirection] = new("Start Direction", row => row.StartDirection),
            [ReportColumn.EndDirection] = new("End Direction", row => row.EndDirection),
            [ReportColumn.ChordLength] = new("Chord Length", row => row.ChordLength),
            [ReportColumn.ChordDirection] = new("Chord Direction", row => row.ChordDirection),
            [ReportColumn.PIStation] = new("PI Station", row => row.PIStation),
            [ReportColumn.SPIStation] = new("SPI Station", row => row.SPIStation),
            [ReportColumn.SpiralType] = new("Spiral Type", row => row.SpiralType),
            [ReportColumn.SpiralA] = new("Spiral A", row => row.SpiralA),
            [ReportColumn.SpiralK] = new("Spiral K", row => row.SpiralK),
            [ReportColumn.SpiralP] = new("Spiral P", row => row.SpiralP),
            [ReportColumn.Clockwise] = new("Clockwise", row => row.Clockwise),
            [ReportColumn.GroupIndex] = new("Group Index", row => row.GroupIndex),
            [ReportColumn.GroupSubEntityIndex] = new("Group Sub-Index", row => row.GroupSubEntityIndex),
            [ReportColumn.HighestDesignSpeed] = new("Highest Design Speed", row => row.HighestDesignSpeed),
            [ReportColumn.Notes] = new("Notes", row => row.Notes),
        };

    public static IReadOnlyList<ReportGeometryKind> DefaultGeometryKinds { get; } =
        new[]
        {
            ReportGeometryKind.Line,
            ReportGeometryKind.Arc,
            ReportGeometryKind.Spiral,
        };

    public static IReadOnlyList<ReportColumn> DefaultColumns { get; } =
        new[]
        {
            ReportColumn.Sequence,
            ReportColumn.ParentEntityType,
            ReportColumn.GeometryType,
            ReportColumn.StartStation,
            ReportColumn.EndStation,
            ReportColumn.Length,
            ReportColumn.Radius,
            ReportColumn.RadiusIn,
            ReportColumn.RadiusOut,
            ReportColumn.SpiralType,
            ReportColumn.StartX,
            ReportColumn.StartY,
            ReportColumn.EndX,
            ReportColumn.EndY,
            ReportColumn.Notes,
        };

    public static IReadOnlyList<ReportColumn> AllColumns { get; } =
        OrderedColumns;

    public static string GetDisplayName(ReportColumn column)
    {
        return Definitions[column].HeaderText;
    }

    public static object? GetValue(AlignmentGeometryRow row, ReportColumn column)
    {
        return Definitions[column].ValueAccessor(row);
    }

    public static DataTable BuildDataTable(
        AlignmentReportDocument report,
        IReadOnlyList<ReportColumn> selectedColumns)
    {
        var orderedColumns = (selectedColumns?.Count ?? 0) > 0
            ? selectedColumns.Distinct().ToArray()
            : DefaultColumns;

        var table = new DataTable("AlignmentGeometry");
        foreach (var column in orderedColumns)
        {
            table.Columns.Add(GetDisplayName(column), typeof(object));
        }

        foreach (var row in report.Rows)
        {
            var values = orderedColumns
                .Select(column => GetValue(row, column) ?? string.Empty)
                .ToArray();
            table.Rows.Add(values);
        }

        return table;
    }

    private sealed class ColumnDefinition
    {
        public ColumnDefinition(string headerText, Func<AlignmentGeometryRow, object?> valueAccessor)
        {
            HeaderText = headerText;
            ValueAccessor = valueAccessor;
        }

        public string HeaderText { get; }

        public Func<AlignmentGeometryRow, object?> ValueAccessor { get; }
    }
}
