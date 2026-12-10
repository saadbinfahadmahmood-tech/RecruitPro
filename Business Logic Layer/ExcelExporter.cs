using ClosedXML.Excel;

namespace Recruit_Pro.Business_Logic_Layer
{
    // Turns a list of rows into an .xlsx file (used by the "Export" buttons)
    public class ExcelExporter
    {
        public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        public static byte[] Export(string sheetName, List<string> headers, List<List<string>> rows)
        {
            using var workbook = new XLWorkbook();
            AddSheet(workbook, sheetName, headers, rows);
            return Save(workbook);
        }

        public static IXLWorksheet AddSheet(XLWorkbook workbook, string name, IReadOnlyList<string> headers,
            IEnumerable<IEnumerable<string?>> rows, int headerRow = 1)
        {
            var sheet = workbook.Worksheets.Add(name);
            for (int column = 0; column < headers.Count; column++)
                sheet.Cell(headerRow, column + 1).Value = headers[column];

            var heading = sheet.Range(headerRow, 1, headerRow, headers.Count);
            heading.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
            heading.Style.Fill.BackgroundColor = XLColor.FromHtml("#3730A3");
            sheet.SheetView.FreezeRows(headerRow);

            int rowNumber = headerRow + 1;
            foreach (var row in rows)
            {
                int column = 1;
                foreach (var value in row)
                    sheet.Cell(rowNumber, column++).Value = value ?? "";
                rowNumber++;
            }

            var used = sheet.Range(headerRow, 1, rowNumber - 1, headers.Count);
            used.SetAutoFilter();
            sheet.Columns(1, headers.Count).AdjustToContents(headerRow, Math.Min(rowNumber - 1, headerRow + 100), 10, 44);
            used.Style.Alignment.WrapText = true;
            return sheet;
        }

        public static byte[] Save(XLWorkbook workbook)
        {
            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }
    }
}
