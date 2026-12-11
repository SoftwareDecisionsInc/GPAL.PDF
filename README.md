# GPAL.PDF

PDF reading for [GPAL](https://gpal.sditx.com/), the Generally Positive Automation Library.

GPAL.PDF reads a PDF's text as plain text, or as a table of rows and cells, and draws its pages as pictures or
picture files. A page that is a scan has no text to read, so draw it and hand the picture to GPAL.OCR. The
reading itself lives in this package, with PDFium, so GPAL carries none of its weight unless a workflow needs it.

## Use

Add the package, then register it once at startup, before the first GPAL.PDF:

```csharp
using GenerallyPositive;
using GenerallyPositive.PDF;

GPALPDF.Register();

IGPALGrid<string> rows = null;
GPAL.PDF
    .WithInput((GPALFile)@"C:\downloads\statement.pdf")
    .SaveTo(ref rows);
```

Without it, GPAL.PDF reads nothing and GPAL publishes an error saying the package is needed.

## Requirements

- Windows, on .NET 10 (target net10.0-windows) or .NET Framework 4.8
- A 32-bit or 64-bit process: PDFium ships both
- GPAL, installed with this package

Documentation: https://gpal.sditx.com/docs/concepts
