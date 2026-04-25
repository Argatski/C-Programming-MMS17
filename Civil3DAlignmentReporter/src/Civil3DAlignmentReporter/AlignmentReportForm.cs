using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

using Autodesk.AutoCAD.DatabaseServices;

namespace Civil3DAlignmentReporter;

public sealed class AlignmentReportForm : Form
{
    private readonly AlignmentReportService _reportService;
    private readonly ExcelReportExporter _exporter;
    private readonly IReadOnlyList<AlignmentSelectionItem> _availableAlignments;

    private readonly ComboBox _alignmentComboBox;
    private readonly CheckedListBox _geometryCheckedListBox;
    private readonly CheckedListBox _columnCheckedListBox;
    private readonly DataGridView _previewGrid;
    private readonly Label _summaryLabel;
    private readonly Button _previewButton;
    private readonly Button _exportButton;
    private readonly Button _closeButton;

    private AlignmentReportDocument? _lastReport;

    public AlignmentReportForm(
        AlignmentReportService reportService,
        ExcelReportExporter exporter,
        IReadOnlyList<AlignmentSelectionItem> availableAlignments)
    {
        _reportService = reportService ?? throw new ArgumentNullException(nameof(reportService));
        _exporter = exporter ?? throw new ArgumentNullException(nameof(exporter));
        _availableAlignments = availableAlignments ?? throw new ArgumentNullException(nameof(availableAlignments));

        Text = "Civil 3D Alignment Reporter";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1200, 760);
        Width = 1300;
        Height = 820;

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12),
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var optionsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 3,
            RowCount = 2,
            AutoSize = true,
        };
        optionsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        optionsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        optionsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));

        optionsLayout.Controls.Add(CreateLabel("Alignment"), 0, 0);
        optionsLayout.Controls.Add(CreateLabel("Geometry types"), 1, 0);
        optionsLayout.Controls.Add(CreateLabel("Columns for Excel / preview"), 2, 0);

        _alignmentComboBox = new ComboBox
        {
            Dock = DockStyle.Top,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FormattingEnabled = true,
            Margin = new Padding(0, 0, 12, 0),
        };
        _alignmentComboBox.Items.AddRange(_availableAlignments.Cast<object>().ToArray());
        if (_alignmentComboBox.Items.Count > 0)
        {
            _alignmentComboBox.SelectedIndex = 0;
        }

        _geometryCheckedListBox = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            Height = 120,
            Margin = new Padding(0, 0, 12, 0),
        };
        foreach (var geometryKind in ReportColumnCatalog.DefaultGeometryKinds)
        {
            _geometryCheckedListBox.Items.Add(geometryKind, true);
        }

        _columnCheckedListBox = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            Height = 180,
        };

        foreach (var column in ReportColumnCatalog.AllColumns)
        {
            var isDefault = ReportColumnCatalog.DefaultColumns.Contains(column);
            _columnCheckedListBox.Items.Add(new ReportColumnListItem(column), isDefault);
        }

        optionsLayout.Controls.Add(_alignmentComboBox, 0, 1);
        optionsLayout.Controls.Add(_geometryCheckedListBox, 1, 1);
        optionsLayout.Controls.Add(_columnCheckedListBox, 2, 1);

        var previewLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
        };
        previewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        previewLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _summaryLabel = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Padding = new Padding(0, 0, 0, 8),
            Text = "Choose an alignment and click Preview.",
        };

        _previewGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
        };

        previewLayout.Controls.Add(_summaryLabel, 0, 0);
        previewLayout.Controls.Add(_previewGrid, 0, 1);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
        };

        _previewButton = new Button
        {
            Text = "Preview",
            AutoSize = true,
        };
        _previewButton.Click += (_, _) => PreviewReport();

        _exportButton = new Button
        {
            Text = "Export to Excel",
            AutoSize = true,
        };
        _exportButton.Click += (_, _) => ExportReport();

        _closeButton = new Button
        {
            Text = "Close",
            AutoSize = true,
        };
        _closeButton.Click += (_, _) => Close();

        buttonPanel.Controls.Add(_previewButton);
        buttonPanel.Controls.Add(_exportButton);
        buttonPanel.Controls.Add(_closeButton);

        mainLayout.Controls.Add(optionsLayout, 0, 0);
        mainLayout.Controls.Add(previewLayout, 0, 1);
        mainLayout.Controls.Add(buttonPanel, 0, 2);

        Controls.Add(mainLayout);
    }

    private void PreviewReport()
    {
        var selection = GetSelectedAlignment();
        if (selection == null)
        {
            MessageBox.Show(this, "Please select an alignment first.", "Alignment Reporter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var options = BuildOptions();
        if (options.IncludedGeometryKinds.Count == 0)
        {
            MessageBox.Show(this, "Select at least one geometry type.", "Alignment Reporter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (options.SelectedColumns.Count == 0)
        {
            MessageBox.Show(this, "Select at least one column to visualize/export.", "Alignment Reporter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            _lastReport = _reportService.BuildReport(selection.AlignmentId, options);
            _previewGrid.DataSource = ReportColumnCatalog.BuildDataTable(_lastReport, options.SelectedColumns);
            _summaryLabel.Text = string.Format(
                "Alignment: {0} | Stations: {1} - {2} | Entities: {3} | Preview rows: {4}",
                _lastReport.Header.Name,
                ReportFormatting.FormatNumber(_lastReport.Header.StartingStation),
                ReportFormatting.FormatNumber(_lastReport.Header.EndingStation),
                _lastReport.Header.EntityCount,
                _lastReport.Rows.Count);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Preview failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ExportReport()
    {
        if (_lastReport == null)
        {
            PreviewReport();
        }

        if (_lastReport == null)
        {
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Export alignment report",
            Filter = "Excel XML Workbook (*.xml)|*.xml|CSV file (*.csv)|*.csv",
            FileName = _lastReport.Header.Name + "_AlignmentReport.xml",
            AddExtension = true,
            DefaultExt = "xml",
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _exporter.Export(dialog.FileName, _lastReport);
            MessageBox.Show(this, "Report exported successfully.", "Alignment Reporter", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private AlignmentReportOptions BuildOptions()
    {
        var geometries = _geometryCheckedListBox.CheckedItems
            .Cast<object>()
            .Select(item => (ReportGeometryKind)item)
            .ToArray();

        var columns = _columnCheckedListBox.CheckedItems
            .Cast<ReportColumnListItem>()
            .Select(item => item.Column)
            .ToArray();

        return new AlignmentReportOptions(geometries, columns);
    }

    private AlignmentSelectionItem? GetSelectedAlignment()
    {
        return _alignmentComboBox.SelectedItem as AlignmentSelectionItem;
    }

    private static Label CreateLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 4),
        };
    }

    private sealed class ReportColumnListItem
    {
        public ReportColumnListItem(ReportColumn column)
        {
            Column = column;
        }

        public ReportColumn Column { get; }

        public override string ToString()
        {
            return ReportColumnCatalog.GetDisplayName(Column);
        }
    }
}
