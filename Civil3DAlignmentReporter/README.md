## Civil 3D Alignment Reporter

WinForms plugin for Autodesk Civil 3D that:

- shows all available alignments in the active drawing
- lets the user choose one alignment from a list
- extracts geometry information for lines, arcs, spirals, and compound entities
- previews the report in a grid
- exports the selected information to an Excel-friendly file
- lets the user choose which geometry types and which columns are exported

### Main command

After loading the built DLL in Civil 3D, run:

`ALIGNMENTREPORT`

### What the plugin reports

Depending on the selected geometry and column options, the report can include:

- sequence number
- parent entity type
- geometry type
- start / end station
- length
- start / end coordinates
- midpoint or center-related coordinates where available
- radius / radius in / radius out
- delta
- direction values
- chord data
- PI / SPI station
- spiral type
- spiral A / K / P values
- clockwise flag
- curve group index / subentity index
- highest design speed
- notes

### Excel export

The exporter supports:

- `*.xml` - Spreadsheet XML workbook that opens directly in Excel with `Summary` and `Geometry` sheets
- `*.csv` - simple fallback export

### Build note

This repository does not include Autodesk Civil 3D assemblies. You must build on a Windows machine with Civil 3D installed and update the Autodesk DLL paths in the project file.

See:

- `docs/SETUP.md`

