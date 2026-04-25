using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;

namespace Civil3DAlignmentReporter;

public sealed class AlignmentReportService
{
    public IReadOnlyList<AlignmentSelectionItem> GetAvailableAlignments()
    {
        var results = new List<AlignmentSelectionItem>();
        var database = HostApplicationServices.WorkingDatabase;

        using var transaction = database.TransactionManager.StartOpenCloseTransaction();
        foreach (ObjectId alignmentId in civilDocument.GetAlignmentIds())
        {
            if (!alignmentId.IsValid || alignmentId.IsErased)
            {
                continue;
            }

            var alignment = transaction.GetObject(alignmentId, OpenMode.ForRead) as Alignment;
            if (alignment == null)
            {
                continue;
            }

            results.Add(
                new AlignmentSelectionItem(
                    alignmentId,
                    alignment.Name,
                    alignment.StartingStation,
                    alignment.EndingStation));
        }

        transaction.Commit();

        return results
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public AlignmentReportDocument BuildReport(ObjectId alignmentId, AlignmentReportOptions options)
    {
        var civilDocument = CivilApplication.ActiveDocument;
        var database = HostApplicationServices.WorkingDatabase;

        using var transaction = database.TransactionManager.StartOpenCloseTransaction();
        var alignment = transaction.GetObject(alignmentId, OpenMode.ForRead) as Alignment
            ?? throw new InvalidOperationException("The selected alignment could not be opened.");

        var header = new AlignmentReportHeader
        {
            Name = alignment.Name,
            Description = alignment.Description ?? string.Empty,
            SiteName = alignment.SiteName ?? string.Empty,
            StyleName = SafeToString(() => ReadProperty<object>(alignment, "StyleName")),
            StartingStation = alignment.StartingStation,
            EndingStation = alignment.EndingStation,
            Length = alignment.Length,
            EntityCount = alignment.Entities.Count,
        };

        var rows = BuildRows(alignment, options);

        transaction.Commit();

        return new AlignmentReportDocument(header, rows, options, DateTime.UtcNow);
    }

    private static IReadOnlyList<AlignmentGeometryRow> BuildRows(Alignment alignment, AlignmentReportOptions options)
    {
        var rows = new List<AlignmentGeometryRow>();
        var includeKinds = new HashSet<ReportGeometryKind>(options.IncludedGeometryKinds);
        var sequence = 1;

        foreach (AlignmentEntity entity in alignment.Entities)
        {
            switch (entity)
            {
                case AlignmentLine line:
                    if (includeKinds.Contains(ReportGeometryKind.Line))
                    {
                        rows.Add(CreateLineRow(sequence++, entity.EntityType.ToString(), line));
                    }
                    break;

                case AlignmentArc arc:
                    if (includeKinds.Contains(ReportGeometryKind.Arc))
                    {
                        rows.Add(CreateArcRow(sequence++, entity.EntityType.ToString(), arc));
                    }
                    break;

                case AlignmentSpiral spiral:
                    if (includeKinds.Contains(ReportGeometryKind.Spiral))
                    {
                        rows.Add(CreateSpiralRow(sequence++, entity.EntityType.ToString(), spiral));
                    }
                    break;

                default:
                    AppendCompoundEntityRows(entity, includeKinds, rows, ref sequence);
                    break;
            }
        }

        return rows;
    }

    private static void AppendCompoundEntityRows(
        AlignmentEntity entity,
        ISet<ReportGeometryKind> includeKinds,
        ICollection<AlignmentGeometryRow> rows,
        ref int sequence)
    {
        for (var index = 0; index < entity.SubEntityCount; index++)
        {
            var subEntity = GetSubEntity(entity, index);
            if (subEntity == null)
            {
                continue;
            }

            switch (subEntity.SubEntityType)
            {
                case AlignmentSubEntityType.Line when includeKinds.Contains(ReportGeometryKind.Line):
                    rows.Add(CreateLineRow(sequence++, entity.EntityType.ToString(), subEntity as AlignmentSubEntityLine, entity));
                    break;

                case AlignmentSubEntityType.Arc when includeKinds.Contains(ReportGeometryKind.Arc):
                    rows.Add(CreateArcRow(sequence++, entity.EntityType.ToString(), subEntity as AlignmentSubEntityArc, entity));
                    break;

                case AlignmentSubEntityType.Spiral when includeKinds.Contains(ReportGeometryKind.Spiral):
                    rows.Add(CreateSpiralRow(sequence++, entity.EntityType.ToString(), subEntity as AlignmentSubEntitySpiral, entity));
                    break;
            }
        }
    }

    private static AlignmentGeometryRow CreateLineRow(int sequence, string parentEntityType, AlignmentLine line)
    {
        var midpoint = line.MidPoint;
        return new AlignmentGeometryRow
        {
            Sequence = sequence,
            ParentEntityType = parentEntityType,
            GeometryKind = ReportGeometryKind.Line,
            GeometryType = "Line",
            StartStation = line.StartStation,
            EndStation = line.EndStation,
            Length = line.Length,
            StartX = line.StartPoint.X,
            StartY = line.StartPoint.Y,
            EndX = line.EndPoint.X,
            EndY = line.EndPoint.Y,
            MidX = midpoint.X,
            MidY = midpoint.Y,
            StartDirection = line.StartDirection,
            EndDirection = line.EndDirection,
            HighestDesignSpeed = SafeRead(() => line.HighestDesignSpeed),
            Notes = "Single tangent entity",
        };
    }

    private static AlignmentGeometryRow CreateLineRow(
        int sequence,
        string parentEntityType,
        AlignmentSubEntityLine? line,
        AlignmentEntity parentEntity)
    {
        if (line == null)
        {
            return CreateFallbackRow(sequence, parentEntityType, ReportGeometryKind.Line, "Line", "Line sub-entity could not be read.");
        }

        var midpoint = line.MidPoint;
        return new AlignmentGeometryRow
        {
            Sequence = sequence,
            ParentEntityType = parentEntityType,
            GeometryKind = ReportGeometryKind.Line,
            GeometryType = "Line",
            StartStation = line.StartStation,
            EndStation = line.EndStation,
            Length = line.Length,
            StartX = line.StartPoint.X,
            StartY = line.StartPoint.Y,
            EndX = line.EndPoint.X,
            EndY = line.EndPoint.Y,
            MidX = midpoint.X,
            MidY = midpoint.Y,
            Direction = SafeRead(() => line.Direction),
            GroupIndex = SafeToString(() => line.CurveGroupIndex),
            GroupSubEntityIndex = SafeToString(() => line.CurveGroupSubEntityIndex),
            Notes = string.Format("Flattened from {0}", parentEntity.EntityType),
        };
    }

    private static AlignmentGeometryRow CreateArcRow(int sequence, string parentEntityType, AlignmentArc arc)
    {
        return new AlignmentGeometryRow
        {
            Sequence = sequence,
            ParentEntityType = parentEntityType,
            GeometryKind = ReportGeometryKind.Arc,
            GeometryType = "Arc",
            StartStation = arc.StartStation,
            EndStation = arc.EndStation,
            Length = arc.Length,
            StartX = arc.StartPoint.X,
            StartY = arc.StartPoint.Y,
            EndX = arc.EndPoint.X,
            EndY = arc.EndPoint.Y,
            Radius = arc.Radius,
            Delta = arc.Delta,
            StartDirection = arc.StartDirection,
            EndDirection = arc.EndDirection,
            ChordLength = arc.ChordLength,
            ChordDirection = arc.ChordDirection,
            PIStation = arc.PIStation,
            Clockwise = arc.Clockwise,
            GroupIndex = SafeToString(() => arc.CurveGroupIndex),
            GroupSubEntityIndex = SafeToString(() => arc.CurveGroupSubEntityIndex),
            HighestDesignSpeed = SafeRead(() => arc.HighestDesignSpeed),
            Notes = "Single arc entity",
        };
    }

    private static AlignmentGeometryRow CreateArcRow(
        int sequence,
        string parentEntityType,
        AlignmentSubEntityArc? arc,
        AlignmentEntity parentEntity)
    {
        if (arc == null)
        {
            return CreateFallbackRow(sequence, parentEntityType, ReportGeometryKind.Arc, "Arc", "Arc sub-entity could not be read.");
        }

        var centerPoint = ReadProperty<Point2d?>(arc, "CenterPoint");
        return new AlignmentGeometryRow
        {
            Sequence = sequence,
            ParentEntityType = parentEntityType,
            GeometryKind = ReportGeometryKind.Arc,
            GeometryType = "Arc",
            StartStation = arc.StartStation,
            EndStation = arc.EndStation,
            Length = arc.Length,
            StartX = arc.StartPoint.X,
            StartY = arc.StartPoint.Y,
            EndX = arc.EndPoint.X,
            EndY = arc.EndPoint.Y,
            MidX = centerPoint.HasValue ? centerPoint.Value.X : null,
            MidY = centerPoint.HasValue ? centerPoint.Value.Y : null,
            Radius = ReadProperty<double?>(arc, "Radius"),
            Delta = ReadProperty<double?>(arc, "Delta"),
            GroupIndex = SafeToString(() => arc.CurveGroupIndex),
            GroupSubEntityIndex = SafeToString(() => arc.CurveGroupSubEntityIndex),
            Notes = string.Format("Flattened from {0}", parentEntity.EntityType),
        };
    }

    private static AlignmentGeometryRow CreateSpiralRow(int sequence, string parentEntityType, AlignmentSpiral spiral)
    {
        return new AlignmentGeometryRow
        {
            Sequence = sequence,
            ParentEntityType = parentEntityType,
            GeometryKind = ReportGeometryKind.Spiral,
            GeometryType = "Spiral",
            StartStation = spiral.StartStation,
            EndStation = spiral.EndStation,
            Length = spiral.Length,
            StartX = spiral.StartPoint.X,
            StartY = spiral.StartPoint.Y,
            EndX = spiral.EndPoint.X,
            EndY = spiral.EndPoint.Y,
            RadiusIn = spiral.RadiusIn,
            RadiusOut = spiral.RadiusOut,
            Delta = spiral.Delta,
            StartDirection = spiral.StartDirection,
            EndDirection = spiral.EndDirection,
            SPIStation = spiral.SPIStation,
            SpiralType = SafeRead(() => spiral.SpiralType.ToString()),
            SpiralA = spiral.A,
            SpiralK = spiral.K,
            SpiralP = spiral.P,
            GroupIndex = SafeToString(() => spiral.CurveGroupIndex),
            GroupSubEntityIndex = SafeToString(() => spiral.CurveGroupSubEntityIndex),
            HighestDesignSpeed = SafeRead(() => spiral.HighestDesignSpeed),
            Notes = "Single spiral entity",
        };
    }

    private static AlignmentGeometryRow CreateSpiralRow(
        int sequence,
        string parentEntityType,
        AlignmentSubEntitySpiral? spiral,
        AlignmentEntity parentEntity)
    {
        if (spiral == null)
        {
            return CreateFallbackRow(sequence, parentEntityType, ReportGeometryKind.Spiral, "Spiral", "Spiral sub-entity could not be read.");
        }

        return new AlignmentGeometryRow
        {
            Sequence = sequence,
            ParentEntityType = parentEntityType,
            GeometryKind = ReportGeometryKind.Spiral,
            GeometryType = "Spiral",
            StartStation = spiral.StartStation,
            EndStation = spiral.EndStation,
            Length = spiral.Length,
            StartX = spiral.StartPoint.X,
            StartY = spiral.StartPoint.Y,
            EndX = spiral.EndPoint.X,
            EndY = spiral.EndPoint.Y,
            RadiusIn = SafeRead(() => spiral.RadiusIn),
            RadiusOut = SafeRead(() => spiral.RadiusOut),
            Delta = SafeRead(() => spiral.Delta),
            StartDirection = SafeRead(() => spiral.StartDirection),
            EndDirection = SafeRead(() => spiral.EndDirection),
            SPIStation = SafeRead(() => spiral.SPIStation),
            SpiralType = SafeRead(() => spiral.SpiralType.ToString()),
            SpiralA = SafeRead(() => spiral.A),
            SpiralK = SafeRead(() => spiral.K),
            SpiralP = SafeRead(() => spiral.P),
            GroupIndex = SafeToString(() => spiral.CurveGroupIndex),
            GroupSubEntityIndex = SafeToString(() => spiral.CurveGroupSubEntityIndex),
            Notes = string.Format("Flattened from {0}", parentEntity.EntityType),
        };
    }

    private static AlignmentGeometryRow CreateFallbackRow(
        int sequence,
        string parentEntityType,
        ReportGeometryKind geometryKind,
        string geometryType,
        string notes)
    {
        return new AlignmentGeometryRow
        {
            Sequence = sequence,
            ParentEntityType = parentEntityType,
            GeometryKind = geometryKind,
            GeometryType = geometryType,
            Notes = notes,
        };
    }

    private static T? SafeRead<T>(Func<T> getter)
    {
        try
        {
            return getter();
        }
        catch
        {
            return default;
        }
    }

    private static AlignmentSubEntity? GetSubEntity(AlignmentEntity entity, int index)
    {
        try
        {
            var propertyInfo = entity.GetType().GetProperty(
                "Item",
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                returnType: null,
                types: new[] { typeof(int) },
                modifiers: null);

            return propertyInfo?.GetValue(entity, new object[] { index }) as AlignmentSubEntity;
        }
        catch
        {
            return null;
        }
    }

    private static T? ReadProperty<T>(object target, string propertyName)
    {
        try
        {
            var propertyInfo = target
                .GetType()
                .GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);

            if (propertyInfo == null)
            {
                return default;
            }

            var value = propertyInfo.GetValue(target);
            if (value == null)
            {
                return default;
            }

            if (value is T typedValue)
            {
                return typedValue;
            }

            return (T)Convert.ChangeType(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T));
        }
        catch
        {
            return default;
        }
    }

    private static string SafeToString<T>(Func<T> getter)
    {
        try
        {
            return getter()?.ToString() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }
}
