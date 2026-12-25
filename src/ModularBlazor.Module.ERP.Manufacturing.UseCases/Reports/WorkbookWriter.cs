using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace ModularBlazor.Module.ERP.Manufacturing.UseCases.Reports;

/// <summary>One row of a sheet. Bold rows are headings and totals.</summary>
public sealed record SheetRow(object?[] Cells, bool Bold = false);

public sealed record Sheet(string Name, IReadOnlyList<SheetRow> Rows);

/// <summary>
/// Sheets as an .xlsx workbook. Numbers are numbers (money with two decimals), so Excel can add them; text is written as text, never as a formula.
/// Only what the exports need, so the module carries no spreadsheet library.
/// </summary>
public static class WorkbookWriter
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const int Plain = 0, BoldStyle = 1, Money = 2, BoldMoney = 3;

    public static byte[] Write(IReadOnlyList<Sheet> sheets, bool rightToLeft)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var overrides = string.Concat(sheets.Select((_, i) =>
                $"<Override PartName=\"/xl/worksheets/sheet{i + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"));
            Part(zip, "[Content_Types].xml",
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                overrides + "</Types>");
            Part(zip, "_rels/.rels",
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                $"<Relationship Id=\"rId1\" Type=\"{Relations}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Part(zip, "xl/workbook.xml",
                $"<workbook xmlns=\"{Main}\" xmlns:r=\"{Relations}\"><sheets>" +
                string.Concat(sheets.Select((s, i) => $"<sheet name=\"{SecurityElement.Escape(SheetName(s.Name))}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>")) +
                "</sheets></workbook>");
            Part(zip, "xl/_rels/workbook.xml.rels",
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                string.Concat(sheets.Select((_, i) => $"<Relationship Id=\"rId{i + 1}\" Type=\"{Relations}/worksheet\" Target=\"worksheets/sheet{i + 1}.xml\"/>")) +
                $"<Relationship Id=\"rId{sheets.Count + 1}\" Type=\"{Relations}/styles\" Target=\"styles.xml\"/></Relationships>");
            Part(zip, "xl/styles.xml",
                $"<styleSheet xmlns=\"{Main}\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
                "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
                "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"4\">" +
                "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
                "<xf numFmtId=\"2\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
                "<xf numFmtId=\"2\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/>" +
                "</cellXfs></styleSheet>");

            for (var i = 0; i < sheets.Count; i++)
            {
                var sheet = new StringBuilder($"<worksheet xmlns=\"{Main}\">");
                sheet.Append("<sheetViews><sheetView workbookViewId=\"0\"").Append(rightToLeft ? " rightToLeft=\"1\"" : "").Append("/></sheetViews><sheetData>");
                foreach (var row in sheets[i].Rows)
                {
                    sheet.Append("<row>");
                    foreach (var cell in row.Cells)
                    {
                        switch (cell)
                        {
                            case decimal d:
                                sheet.Append("<c s=\"").Append(row.Bold ? BoldMoney : Money).Append("\"><v>").Append(d.ToString(CultureInfo.InvariantCulture)).Append("</v></c>");
                                break;
                            case int n:
                                sheet.Append("<c s=\"").Append(row.Bold ? BoldStyle : Plain).Append("\"><v>").Append(n.ToString(CultureInfo.InvariantCulture)).Append("</v></c>");
                                break;
                            case null:
                                sheet.Append("<c/>");
                                break;
                            default:
                                var text = cell is DateOnly date ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : cell.ToString()!;
                                sheet.Append("<c s=\"").Append(row.Bold ? BoldStyle : Plain).Append("\" t=\"inlineStr\"><is><t>").Append(SecurityElement.Escape(Clean(text))).Append("</t></is></c>");
                                break;
                        }
                    }
                    sheet.Append("</row>");
                }
                Part(zip, $"xl/worksheets/sheet{i + 1}.xml", sheet.Append("</sheetData></worksheet>").ToString());
            }
        }
        return stream.ToArray();
    }

    /// <summary>A sheet name is at most 31 characters and has none of <c>: \\ / ? * [ ]</c>.</summary>
    private static string SheetName(string name)
    {
        var clean = new string([.. name.Where(c => !":\\/?*[]".Contains(c))]).Trim();
        return clean.Length == 0 ? "Sheet" : clean.Length > 31 ? clean[..31] : clean;
    }

    /// <summary>Drops the control characters XML cannot hold.</summary>
    private static string Clean(string text) => new([.. text.Where(c => c >= ' ' || c is '\t' or '\n')]);

    private static void Part(ZipArchive zip, string name, string xml)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(xml);
    }
}
