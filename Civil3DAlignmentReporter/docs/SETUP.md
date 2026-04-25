## Build and load in Civil 3D

### 1. Open in Visual Studio on Windows

Use Visual Studio 2022 or newer on a machine where Civil 3D is installed.

### 2. Update Autodesk DLL paths

Edit `src/Civil3DAlignmentReporter/Civil3DAlignmentReporter.csproj` and update:

- `$(Civil3DInstallDir)\AcMgd.dll`
- `$(Civil3DInstallDir)\AcDbMgd.dll`
- `$(Civil3DInstallDir)\AcCoreMgd.dll`
- `$(Civil3DInstallDir)\AecBaseMgd.dll`
- `$(Civil3DInstallDir)\AeccDbMgd.dll`
- `$(Civil3DInstallDir)\AeccMgd.dll`

Example:

```xml
<Civil3DInstallDir>C:\Program Files\Autodesk\AutoCAD 2025</Civil3DInstallDir>
```

or the Civil 3D install folder on your machine.

### 3. Restore/build

Build the project in `Release|x64`.

Target framework:

- `.NET Framework 4.8`

### 4. Load the DLL

Inside Civil 3D:

1. Start `NETLOAD`
2. Select `Civil3DAlignmentReporter.dll`
3. Run the command:

```text
ALIGNMENTREPORT
```

### 5. Use the form

The form allows you to:

- choose an alignment from the current drawing
- include/exclude lines, arcs, spirals
- choose which columns to preview and export
- preview the geometry in a grid
- export to:
  - Excel 2003 XML workbook (`.xml`)
  - CSV (`.csv`)

### Notes

- Excel XML opens directly in Microsoft Excel and keeps a worksheet-style layout without requiring Office Interop.
- If you want native `.xlsx`, the easiest next step is adding `DocumentFormat.OpenXml` or `ClosedXML` on a Windows development machine.
- Some Civil 3D properties vary slightly between versions. The plugin uses safe reads for optional properties to reduce version-specific failures.
