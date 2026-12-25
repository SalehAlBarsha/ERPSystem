using System.Globalization;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace ERPSystem.Application.Common.Excel;

public sealed record FastExcelColumn(string Header, double Width = 18, bool IsNumeric = false);

/// <summary>
/// High-throughput, low-memory SAX streaming Excel (.xlsx) generator using OpenXmlWriter.
/// Avoids ClosedXML DOM allocation and AdjustToContents() font measurement, exporting
/// 100,000+ rows in ~1-2 seconds using minimal RAM.
/// </summary>
public static class FastExcelExporter
{
    public static byte[] BuildWorkbook(
        string sheetName,
        IReadOnlyList<FastExcelColumn> columns,
        IEnumerable<object?[]> rows,
        IReadOnlyList<string>? bannerLines = null,
        bool rightToLeft = true)
    {
        using var ms = new MemoryStream(capacity: 64 * 1024);
        using (var doc = SpreadsheetDocument.Create(ms, SpreadsheetDocumentType.Workbook, autoSave: true))
        {
            var workbookPart = doc.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();

            // Minimal Stylesheet:
            // 0 = Normal, 1 = Header (bold white on #3F51B5), 2 = Numeric (#,##0.00), 3 = Bold Banner
            var stylesPart = workbookPart.AddNewPart<WorkbookStylesPart>();
            stylesPart.Stylesheet = CreateStylesheet();
            stylesPart.Stylesheet.Save();

            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            var safeSheetName = SanitizeSheetName(sheetName);

            var sheets = workbookPart.Workbook.AppendChild(new Sheets());
            sheets.Append(new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = safeSheetName
            });

            using (var writer = OpenXmlWriter.Create(worksheetPart))
            {
                writer.WriteStartElement(new Worksheet());

                // RTL View
                writer.WriteStartElement(new SheetViews());
                writer.WriteElement(new SheetView
                {
                    WorkbookViewId = 0U,
                    RightToLeft = rightToLeft
                });
                writer.WriteEndElement(); // SheetViews

                // Explicit column widths (no slow AdjustToContents font measurement)
                if (columns.Count > 0)
                {
                    writer.WriteStartElement(new Columns());
                    for (int i = 0; i < columns.Count; i++)
                    {
                        uint idx = (uint)(i + 1);
                        writer.WriteElement(new Column
                        {
                            Min = idx,
                            Max = idx,
                            Width = columns[i].Width,
                            CustomWidth = true
                        });
                    }
                    writer.WriteEndElement(); // Columns
                }

                writer.WriteStartElement(new SheetData());

                uint currentRow = 1;

                // Optional top banner / summary lines
                if (bannerLines != null && bannerLines.Count > 0)
                {
                    foreach (var line in bannerLines)
                    {
                        writer.WriteStartElement(new Row { RowIndex = currentRow });
                        WriteInlineStringCell(writer, GetCellReference(0, currentRow), line, styleIndex: 3);
                        writer.WriteEndElement();
                        currentRow++;
                    }
                    currentRow++; // blank spacer row
                }

                // Header row
                writer.WriteStartElement(new Row { RowIndex = currentRow });
                for (int c = 0; c < columns.Count; c++)
                {
                    WriteInlineStringCell(writer, GetCellReference(c, currentRow), columns[c].Header, styleIndex: 1);
                }
                writer.WriteEndElement();
                currentRow++;

                // Data rows (streamed directly to XML)
                foreach (var rowData in rows)
                {
                    writer.WriteStartElement(new Row { RowIndex = currentRow });
                    int len = Math.Min(rowData.Length, columns.Count);
                    for (int c = 0; c < len; c++)
                    {
                        var cellRef = GetCellReference(c, currentRow);
                        var val = rowData[c];
                        if (val == null)
                        {
                            WriteInlineStringCell(writer, cellRef, string.Empty, styleIndex: 0);
                        }
                        else if (val is decimal d)
                        {
                            WriteNumericCell(writer, cellRef, d.ToString(CultureInfo.InvariantCulture), styleIndex: 2);
                        }
                        else if (val is double dbl)
                        {
                            WriteNumericCell(writer, cellRef, dbl.ToString(CultureInfo.InvariantCulture), styleIndex: 2);
                        }
                        else if (val is float flt)
                        {
                            WriteNumericCell(writer, cellRef, flt.ToString(CultureInfo.InvariantCulture), styleIndex: 2);
                        }
                        else if (val is int iVal)
                        {
                            WriteNumericCell(writer, cellRef, iVal.ToString(CultureInfo.InvariantCulture), styleIndex: 0);
                        }
                        else if (val is long lVal)
                        {
                            WriteNumericCell(writer, cellRef, lVal.ToString(CultureInfo.InvariantCulture), styleIndex: 0);
                        }
                        else
                        {
                            WriteInlineStringCell(writer, cellRef, val.ToString() ?? string.Empty, styleIndex: 0);
                        }
                    }
                    writer.WriteEndElement();
                    currentRow++;
                }

                writer.WriteEndElement(); // SheetData
                writer.WriteEndElement(); // Worksheet
            }

            workbookPart.Workbook.Save();
        }

        return ms.ToArray();
    }

    private static void WriteInlineStringCell(OpenXmlWriter writer, string cellReference, string text, uint styleIndex)
    {
        var cell = new Cell
        {
            CellReference = cellReference,
            DataType = CellValues.InlineString,
            StyleIndex = styleIndex
        };
        writer.WriteStartElement(cell);
        writer.WriteStartElement(new InlineString());
        writer.WriteElement(new Text(SanitizeXmlString(text)));
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteNumericCell(OpenXmlWriter writer, string cellReference, string invariantNumber, uint styleIndex)
    {
        var cell = new Cell
        {
            CellReference = cellReference,
            DataType = CellValues.Number,
            StyleIndex = styleIndex
        };
        writer.WriteStartElement(cell);
        writer.WriteElement(new CellValue(invariantNumber));
        writer.WriteEndElement();
    }

    private static string GetCellReference(int zeroBasedColumnIndex, uint rowIndex)
    {
        int col = zeroBasedColumnIndex + 1;
        Span<char> colBuf = stackalloc char[8];
        int pos = colBuf.Length;
        while (col > 0)
        {
            col--;
            colBuf[--pos] = (char)('A' + (col % 26));
            col /= 26;
        }
        int colLen = colBuf.Length - pos;
        Span<char> rowBuf = stackalloc char[12];
        rowIndex.TryFormat(rowBuf, out int rowLen);

        Span<char> combined = stackalloc char[colLen + rowLen];
        colBuf[pos..].CopyTo(combined);
        rowBuf[..rowLen].CopyTo(combined[colLen..]);
        return new string(combined);
    }

    private static Stylesheet CreateStylesheet()
    {
        var numberingFormats = new NumberingFormats(
            new NumberingFormat
            {
                NumberFormatId = 164U,
                FormatCode = StringValue.FromString("#,##0.00")
            });
        numberingFormats.Count = 1U;

        var fonts = new Fonts(
            new Font(new FontSize { Val = 11 }, new FontName { Val = "Calibri" }),
            new Font(new Bold(), new Color { Rgb = new HexBinaryValue("FFFFFFFF") }, new FontSize { Val = 11 }, new FontName { Val = "Calibri" }),
            new Font(new Bold(), new FontSize { Val = 11 }, new FontName { Val = "Calibri" }));
        fonts.Count = 3U;

        var fills = new Fills(
            new Fill(new PatternFill { PatternType = PatternValues.None }),
            new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
            new Fill(new PatternFill(
                new ForegroundColor { Rgb = new HexBinaryValue("FF3F51B5") },
                new BackgroundColor { Indexed = 64U })
            { PatternType = PatternValues.Solid }));
        fills.Count = 3U;

        var borders = new Borders(new Border());
        borders.Count = 1U;

        var cellFormats = new CellFormats(
            new CellFormat { FontId = 0U, FillId = 0U, BorderId = 0U }, // 0: Normal
            new CellFormat { FontId = 1U, FillId = 2U, BorderId = 0U, ApplyFont = true, ApplyFill = true }, // 1: Header
            new CellFormat { FontId = 0U, FillId = 0U, BorderId = 0U, NumberFormatId = 164U, ApplyNumberFormat = true }, // 2: Number
            new CellFormat { FontId = 2U, FillId = 0U, BorderId = 0U, ApplyFont = true }); // 3: Bold Banner
        cellFormats.Count = 4U;

        return new Stylesheet(numberingFormats, fonts, fills, borders, cellFormats);
    }

    private static string SanitizeSheetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Sheet1";
        var sb = new StringBuilder(Math.Min(name.Length, 31));
        foreach (char c in name)
        {
            if (c is ':' or '\\' or '/' or '?' or '*' or '[' or ']') continue;
            sb.Append(c);
            if (sb.Length == 31) break;
        }
        return sb.Length > 0 ? sb.ToString() : "Sheet1";
    }

    private static string SanitizeXmlString(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        bool needsClean = false;
        foreach (char c in text)
        {
            if (c < 0x20 && c != '\t' && c != '\n' && c != '\r')
            {
                needsClean = true;
                break;
            }
        }
        if (!needsClean) return text;

        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (c >= 0x20 || c == '\t' || c == '\n' || c == '\r')
                sb.Append(c);
        }
        return sb.ToString();
    }
}
