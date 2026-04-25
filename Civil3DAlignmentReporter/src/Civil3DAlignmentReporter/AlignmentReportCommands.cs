using System;
using System.Windows.Forms;

using AcadApplication = Autodesk.AutoCAD.ApplicationServices.Application;
using Autodesk.AutoCAD.Runtime;

namespace Civil3DAlignmentReporter;

public sealed class AlignmentReportCommands : IExtensionApplication
{
    public void Initialize()
    {
        var document = AcadApplication.DocumentManager.MdiActiveDocument;
        document?.Editor.WriteMessage(
            "\nCivil3DAlignmentReporter loaded. Run ALIGNMENTREPORT to open the alignment reporting window.");
    }

    public void Terminate()
    {
    }

    [CommandMethod("ALIGNMENTREPORT")]
    public void ShowAlignmentReportWindow()
    {
        try
        {
            var reportService = new AlignmentReportService();
            var alignments = reportService.GetAvailableAlignments();
            if (alignments.Count == 0)
            {
                MessageBox.Show(
                    "No alignments were found in the current Civil 3D drawing.",
                    "Civil 3D Alignment Reporter",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            using var form = new AlignmentReportForm(
                reportService,
                new ExcelReportExporter(),
                alignments);
            AcadApplication.ShowModalDialog(form);
        }
        catch (System.Exception ex)
        {
            var document = AcadApplication.DocumentManager.MdiActiveDocument;
            if (document != null)
            {
                document.Editor.WriteMessage(
                    $"\nALIGNMENTREPORT failed: {ex.Message}");
            }
            else
            {
                MessageBox.Show(
                    ex.Message,
                    "Civil 3D Alignment Reporter",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }
}
