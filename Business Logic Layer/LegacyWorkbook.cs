using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace Recruit_Pro.Business_Logic_Layer;

public static class LegacyWorkbook
{
    public const int MaxUploadBytes = 10 * 1024 * 1024;
    public const int MaxDataRows = 5000;
    public sealed record Sheet(string Name, string[] Headers, string Purpose);

    // The order reflects the dependencies used by the importer.
    public static IReadOnlyList<Sheet> Sheets { get; } =
    [
        new("Positions", ["Key", "Title", "Department", "Description", "Gender", "Responsibilities", "Domicile",
            "StartingSalary", "MaximumSalary", "Scale", "MinimumAge", "MaximumAge", "Status", "Remarks",
            "QualificationIds", "ExperienceYears", "ExperienceArea", "CityIds"], "Job positions and their requirements"),
        new("Advertisements", ["Key", "Position", "PostedDate", "ExpiryDate", "IPL", "HiringCriteria", "Remarks"],
            "Advertisements and their hiring criteria"),
        new("Interviewers", ["Key", "Name", "CNIC", "Gender", "Designation", "Department", "Organization", "HiringDate", "Phones"],
            "Panel directory. Portal passwords are set separately"),
        new("Candidates", ["CNIC", "Name", "FatherName", "Gender", "Domicile", "Religion", "DateOfBirth", "Email",
            "Disability", "Address", "LastSalary", "ExpectedSalary", "Status", "Comments", "Phones"], "Candidate profiles"),
        new("Qualifications", ["Key", "CNIC", "DegreeTitle", "QualificationId", "Institute", "StartDate", "EndDate", "Percentage", "Division"],
            "Candidate education history"),
        new("Experience", ["Key", "CNIC", "Designation", "Organization", "StartDate", "EndDate"], "Candidate work history"),
        new("Applications", ["Advertisement", "CNIC", "AppliedDate", "Eligibility", "Remarks", "HRComment"],
            "Applications and recorded HR screening decisions"),
        new("Interviews", ["Key", "Advertisement", "InterviewDateTime"], "Interview schedules"),
        new("Panel members", ["Interview", "Interviewer"], "Assign interviewers to interviews"),
        new("Interview candidates", ["Interview", "CNIC", "Attendance", "Decision", "HiringDate"],
            "Interview roster, attendance, and recorded hiring decisions"),
        new("Evaluations", ["Interview", "CNIC", "Interviewer", "Qualification", "Experience", "Administrative",
            "Knowledge", "Appearance", "Communication", "Recommendation", "Status", "Comments"],
            "Individual panel scores, one row per interview, candidate, and interviewer")
    ];

    public static byte[] Template(string? sheetName)
    {
        using var workbook = new XLWorkbook();
        ExcelExporter.AddSheet(workbook, "Instructions", ["Topic", "How to fill this workbook"],
        [
            ["Header row", "Use the provided headers. Remove unused worksheets or leave them blank."],
            ["Key", "Use a stable unique key such as HR-POS-001. Reuse the same key when referring to an imported row."],
            ["Relationships", "Use a workbook key or id:123 for an existing Recruit Pro ID. Use CNIC to link candidates."],
            ["Dates", "Use Excel dates or type yyyy-mm-dd. For interviews include the time as yyyy-mm-dd HH:mm."],
            ["Text", "Enter CNIC and phone numbers as text. Separate multiple phone numbers or IDs with commas."],
            ["Status values", "Positions: Open, Closed, OnHold. Candidates: Active, Inactive, Blacklisted. Gender: Male, Female, Both (positions only)."],
            ["Decisions", "Eligibility: Eligible, Ineligible, PendingReview. Attendance: Present, Absent, Excused. Hiring: Hired, Rejected, Pending."],
            ["Evaluations", "Recommendation: Recommended, NotRecommended, DecisionPending. Status: Draft or Final. Enter all six whole-number scores."],
            ["Order", "For separate uploads, import parent records before referring to them. The combined workbook resolves dependencies automatically."],
            ["Existing rows", "Imports add records. Existing rows are skipped. Use the corresponding Recruit Pro page to make edits."],
            ["Limit", "Up to 5,000 populated rows in one workbook and 10 MB per upload."]
        ]);
        foreach (var definition in Sheets.Where(sheet => sheetName == null || sheet.Name == sheetName))
        {
            var sheet = ExcelExporter.AddSheet(workbook, definition.Name, definition.Headers, []);
            for (int i = 0; i < definition.Headers.Length; i++)
            {
                if (definition.Headers[i] is "Key" or "CNIC" or "Phones" or "IPL")
                    sheet.Column(i + 1).Style.NumberFormat.Format = "@";
            }
        }
        return ExcelExporter.Save(workbook);
    }

    public static XLWorkbook Open(Stream source)
    {
        using (var zip = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true))
        {
            if (zip.Entries.Count > 2000 || zip.Entries.Sum(entry => (decimal)entry.Length) > 64L * 1024 * 1024)
                throw new InvalidDataException("The expanded workbook is too large.");
        }
        source.Position = 0;
        return new XLWorkbook(source);
    }

    internal sealed class Row(IXLRow row, Dictionary<string, int> columns)
    {
        private IXLCell Cell(string field) => row.Cell(columns[field]);

        public string Text(string field, bool required = false, int limit = 255)
        {
            var cell = Cell(field);
            if (cell.HasFormula) throw new InvalidDataException($"{field} must contain a value, not a formula.");
            string text = cell.GetString().Trim();
            if (required && text.Length == 0) throw new InvalidDataException($"{field} is required.");
            if (text.Length > limit) throw new InvalidDataException($"{field} must be at most {limit} characters.");
            return text;
        }

        public string CNIC() 
        {
            string text = Text("CNIC", true, 20);
            string digits = text.Replace("-", "", StringComparison.Ordinal);
            if (digits.Length != 13 || !digits.All(char.IsAsciiDigit))
                throw new InvalidDataException("CNIC must contain 13 digits.");
            return $"{digits[..5]}-{digits[5..12]}-{digits[12]}";
        }

        public int? Int(string field, int minimum = 0, int maximum = int.MaxValue, bool required = false)
        {
            string text = Text(field, required);
            if (text.Length == 0) return null;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value < minimum || value > maximum)
                throw new InvalidDataException($"{field} must be a whole number between {minimum} and {maximum}.");
            return value;
        }

        public decimal? Decimal(string field, decimal maximum)
        {
            string text = Text(field);
            if (text.Length == 0) return null;
            if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value) || value < 0 || value > maximum)
                throw new InvalidDataException($"{field} must be a number between 0 and {maximum}.");
            return value;
        }

        public DateTime? Date(string field, bool required = false, bool time = false)
        {
            string text = Text(field, required);
            if (text.Length == 0) return null;
            var cell = Cell(field);
            if (cell.DataType == XLDataType.DateTime) return time ? cell.GetDateTime() : cell.GetDateTime().Date;
            string[] formats = time ? ["yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm"] : ["yyyy-MM-dd"];
            if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date;
            throw new InvalidDataException($"{field} must use {(time ? "yyyy-mm-dd HH:mm" : "yyyy-mm-dd")}.");
        }

        public T Choice<T>(string field, T defaultValue, bool required = false) where T : struct, Enum
        {
            string text = Text(field, required);
            if (text.Length == 0) return defaultValue;
            if (Enum.TryParse(text.Replace(" ", "", StringComparison.Ordinal), true, out T value) && Enum.IsDefined(value))
                return value;
            throw new InvalidDataException($"{field} must be one of {string.Join(", ", Enum.GetNames<T>())}.");
        }

        public List<int> Ids(string field)
        {
            var ids = new List<int>();
            foreach (var item in Text(field).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(item, out int id) || id <= 0) throw new InvalidDataException($"{field} needs comma-separated positive IDs.");
                ids.Add(id);
            }
            return ids.Distinct().ToList();
        }

        public List<string> Phones()
        {
            var phones = new List<string>();
            foreach (var item in Text("Phones").Split([',', '/', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Regex.IsMatch(item, @"^\+?[0-9() -]{7,22}$"))
                    throw new InvalidDataException("Enter phone numbers as text, separated by commas.");
                var number = new string(item.Where(char.IsAsciiDigit).ToArray());
                if (number.StartsWith("92") && number.Length == 12) number = "0" + number[2..];
                if (number.Length is < 7 or > 15) throw new InvalidDataException("A phone number must contain 7 to 15 digits.");
                phones.Add(number);
            }
            return phones.Distinct().ToList();
        }
    }
}
