using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;

namespace Recruit_Pro.Business_Logic_Layer
{
    // Reads the application sheet (.xlsx) and imports candidates for ONE advertisement.
    // Run(..., commit:false) = dry run / preview (nothing is written)
    // Run(..., commit:true)  = same validation, then each candidate is saved in its own transaction.
    public class CandidateExcelImporter
    {
        private const int MaxRows = 5000;

        private static readonly string[] DateFormats =
        {
            "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "d.M.yyyy",
            "yyyy-MM-dd", "yyyy/MM/dd", "dd-MMM-yyyy", "d-MMM-yyyy", "dd-MMM-yy", "d-MMM-yy",
            "dd MMM yyyy", "d MMM yyyy", "dd MMMM yyyy", "d MMMM yyyy", "MMM yyyy", "MMMM yyyy", "MMM-yyyy",
            "MM/yyyy", "M/yyyy", "yyyy", "dd/MM/yy", "d/M/yy",
            "dd/MM/yyyy HH:mm:ss", "d/M/yyyy H:mm:ss", "dd-MM-yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "dd/MM/yyyy hh:mm:ss tt"
        };

        private static readonly Regex EmailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
        private static readonly Regex OpenEndedRegex = new Regex(
            @"^(present|current|currently|continue|continued|continuing|ongoing|till date|to date|todate|till now|till present|n/?a|nil|-+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MarksRegex = new Regex(@"^\s*(\d+(?:\.\d+)?)\s*/\s*(\d+(?:\.\d+)?)\s*$", RegexOptions.Compiled);
        private static readonly Regex NumberRegex = new Regex(@"\d[\d,]*(?:\.\d+)?", RegexOptions.Compiled);

        private static readonly string[] QualBlockHeaders = { "startdate", "enddate", "degree", "percentage", "divisiongrade", "marks" };

        private class ColumnMap
        {
            public int Name, Father, Gender, Cnic, Domicile, Religion, Dob, Email, Cell, Disabled, Address;
            public int Eligibility, CommentsFromHr;           // optional columns
            public int LastSalary, ExpectedSalary, Remarks, DateApplied, TimeApplied;
            public List<int> QualBlocks = new List<int>();   // column of each "Institute"
            public List<int> ExpBlocks = new List<int>();    // column of each "Designation", "Designation1" ...
        }

        private class Context
        {
            public IXLWorksheet Sheet = null!;
            public ColumnMap Cols = null!;
            public ImportAdvertisementInfo Ad = null!;
            public DegreeMatcher Matcher = null!;
            public Dictionary<string, int> ManualMap = null!;
            public ImportReport Report = null!;
            public bool Commit;
            public Dictionary<string, int> SeenCnic = new Dictionary<string, int>();
            public Dictionary<string, string> SeenEmail = new Dictionary<string, string>();
        }

        // manualDegreeMap: normalized degree text -> qualification.id (0 = skip that degree)
        public static ImportReport Run(Stream excelStream, int advertisementId, Dictionary<string, int> manualDegreeMap, bool commit)
        {
            ImportReport report = new ImportReport();
            report.AdvertisementId = advertisementId;
            report.Committed = commit;

            ImportAdvertisementInfo? ad = CandidateImportDAL.GetAdvertisementInfo(advertisementId);
            if (ad == null)
            {
                report.FileErrors.Add("The selected advertisement was not found.");
                return report;
            }
            report.AdvertisementTitle = ad.PositionTitle;

            DegreeMatcher matcher = new DegreeMatcher(CandidateImportDAL.GetQualificationOptions());
            matcher.AddSavedAliases(CandidateImportDAL.GetAliasMap());

            XLWorkbook? workbook = null;
            try
            {
                try
                {
                    workbook = new XLWorkbook(excelStream);
                }
                catch (Exception)
                {
                    report.FileErrors.Add("The file could not be read. Please upload a valid .xlsx workbook.");
                    return report;
                }

                if (workbook.Worksheets.Count == 0)
                {
                    report.FileErrors.Add("The workbook has no worksheets.");
                    return report;
                }

                Context ctx = new Context();
                ctx.Sheet = workbook.Worksheet(1);
                ctx.Ad = ad;
                ctx.Matcher = matcher;
                ctx.ManualMap = manualDegreeMap;
                ctx.Report = report;
                ctx.Commit = commit;

                int headerRow, lastRow, lastCol;
                if (!LocateHeader(ctx, out headerRow, out lastRow, out lastCol)) return report;

                for (int r = headerRow + 1; r <= lastRow; r++)
                {
                    if (RowIsBlank(ctx, r)) continue;
                    if (report.Rows.Count >= MaxRows)
                    {
                        report.FileErrors.Add("Only the first " + MaxRows + " rows are processed per import. Split the file and import the rest separately.");
                        break;
                    }
                    report.Rows.Add(ProcessRow(ctx, r));
                }

                if (report.Rows.Count == 0) report.FileErrors.Add("No candidate rows were found below the header row.");
            }
            finally
            {
                if (workbook != null) workbook.Dispose();
            }
            return report;
        }

        // ---------------------------------------------------------------- header handling

        private static bool LocateHeader(Context ctx, out int headerRow, out int lastRow, out int lastCol)
        {
            headerRow = 0; lastRow = 0; lastCol = 0;
            IXLWorksheet ws = ctx.Sheet;
            ImportReport report = ctx.Report;

            IXLRange? used = ws.RangeUsed();
            if (used == null)
            {
                report.FileErrors.Add("The worksheet is empty.");
                return false;
            }
            lastRow = used.RangeAddress.LastAddress.RowNumber;
            lastCol = used.RangeAddress.LastAddress.ColumnNumber;

            // header row = first row (within the top 10) that contains a "CNIC" cell
            int scanLimit = Math.Min(10, lastRow);
            for (int r = 1; r <= scanLimit && headerRow == 0; r++)
            {
                for (int c = 1; c <= lastCol; c++)
                {
                    if (NormalizeHeader(ReadText(ws, r, c)) == "cnic") { headerRow = r; break; }
                }
            }
            if (headerRow == 0)
            {
                report.FileErrors.Add("Could not find the header row (a column named \"CNIC\" is required).");
                return false;
            }

            string[] norm = new string[lastCol + 12];
            for (int i = 0; i < norm.Length; i++) norm[i] = "";
            Dictionary<string, List<int>> byHeader = new Dictionary<string, List<int>>();
            for (int c = 1; c <= lastCol; c++)
            {
                string h = NormalizeHeader(ReadText(ws, headerRow, c));
                norm[c] = h;
                if (h.Length == 0) continue;
                if (!byHeader.ContainsKey(h)) byHeader[h] = new List<int>();
                byHeader[h].Add(c);
            }

            ColumnMap m = new ColumnMap();
            m.Name = First(byHeader, "name");
            m.Father = First(byHeader, "fathername");
            m.Gender = First(byHeader, "gender");
            m.Cnic = First(byHeader, "cnic");
            m.Domicile = First(byHeader, "domicile");
            m.Religion = First(byHeader, "religion");
            m.Dob = First(byHeader, "dob");
            m.Email = First(byHeader, "email");
            m.Cell = First(byHeader, "cell");
            m.Disabled = First(byHeader, "disabled");
            m.Address = First(byHeader, "address");
            m.LastSalary = First(byHeader, "lastsalary");
            m.ExpectedSalary = First(byHeader, "expectedsalary");
            m.Remarks = First(byHeader, "remarks");
            m.Eligibility = First(byHeader, "eligibility", "eligible", "eligibilitystatus");
            m.CommentsFromHr = First(byHeader, "commentsfromhr", "hrcomments", "commentsbyhr", "hrremarks");
            m.DateApplied = First(byHeader, "dateapplied");
            m.TimeApplied = First(byHeader, "timeapplied");

            string[] required = { "name", "fathername", "gender", "cnic", "dob", "email" };
            string[] requiredLabels = { "Name", "Father Name", "Gender", "CNIC", "D.O.B", "Email" };
            for (int i = 0; i < required.Length; i++)
            {
                if (!byHeader.ContainsKey(required[i]))
                    report.FileErrors.Add("Required column \"" + requiredLabels[i] + "\" was not found in the header row.");
            }

            // qualification blocks: Institute, Start Date, End Date, Degree, Percentage, Division / Grade, Marks
            if (byHeader.ContainsKey("institute"))
            {
                foreach (int c in byHeader["institute"])
                {
                    bool ok = true;
                    for (int k = 0; k < QualBlockHeaders.Length; k++)
                    {
                        if (norm[c + 1 + k] != QualBlockHeaders[k]) ok = false;
                    }
                    if (!ok)
                    {
                        report.FileErrors.Add("The qualification block starting at the \"Institute\" column " + ColumnLetter(c) +
                            " does not follow the expected order (Institute, Start Date, End Date, Degree, Percentage, Division / Grade, Marks).");
                        continue;
                    }
                    m.QualBlocks.Add(c);
                }
            }

            // experience blocks: Designation[n], Organization[n], Start Date[n], End Date[n]
            for (int i = 0; i < 6; i++)
            {
                string suffix = (i == 0) ? "" : i.ToString();
                string key = "designation" + suffix;
                if (!byHeader.ContainsKey(key)) continue;
                int c = byHeader[key][0];
                if (norm[c + 1] != "organization" + suffix || !norm[c + 2].StartsWith("startdate") || !norm[c + 3].StartsWith("enddate"))
                {
                    report.FileErrors.Add("The experience block at column " + ColumnLetter(c) +
                        " does not follow the expected order (Designation, Organization, Start Date, End Date).");
                    continue;
                }
                m.ExpBlocks.Add(c);
            }

            ctx.Cols = m;
            return report.FileErrors.Count == 0;
        }

        private static int First(Dictionary<string, List<int>> byHeader, params string[] keys)
        {
            foreach (string key in keys)
            {
                if (byHeader.ContainsKey(key)) return byHeader[key][0];
            }
            return 0;
        }

        private static string NormalizeHeader(string text)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char ch in text.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            }
            return sb.ToString();
        }

        private static string ColumnLetter(int col)
        {
            string s = "";
            while (col > 0)
            {
                int rem = (col - 1) % 26;
                s = (char)('A' + rem) + s;
                col = (col - 1) / 26;
            }
            return s;
        }

        private static bool RowIsBlank(Context ctx, int row)
        {
            ColumnMap m = ctx.Cols;
            return ReadText(ctx.Sheet, row, m.Cnic).Length == 0 &&
                   ReadText(ctx.Sheet, row, m.Name).Length == 0 &&
                   ReadText(ctx.Sheet, row, m.Email).Length == 0;
        }

        // ---------------------------------------------------------------- one row

        private static ImportRowResult ProcessRow(Context ctx, int r)
        {
            IXLWorksheet ws = ctx.Sheet;
            ColumnMap m = ctx.Cols;
            ImportRowResult res = new ImportRowResult();
            res.RowNumber = r;
            res.Name = ReadText(ws, r, m.Name);

            // --- CNIC
            string cnicRaw = ReadText(ws, r, m.Cnic);
            string? cnic = NormalizeCnic(cnicRaw);
            if (cnic == null)
            {
                res.Errors.Add("Invalid CNIC \"" + cnicRaw + "\" (13 digits required).");
                res.Outcome = ImportOutcome.Error;
                return res;
            }
            res.Cnic = cnic;

            if (ctx.SeenCnic.ContainsKey(cnic))
            {
                res.Warnings.Add("Same CNIC already appears in row " + ctx.SeenCnic[cnic] + " of this file - this row is ignored.");
                res.Outcome = ImportOutcome.DuplicateInFile;
                return res;
            }
            ctx.SeenCnic[cnic] = r;

            // --- database checks
            if (CandidateImportDAL.IsBlacklisted(cnic))
            {
                res.Errors.Add("Candidate is blacklisted - not imported.");
                res.Outcome = ImportOutcome.Error;
                return res;
            }

            bool exists = CandidateImportDAL.CandidateExists(cnic);
            if (CandidateImportDAL.ApplicationExists(ctx.Ad.AdvertisementId, cnic))
            {
                res.Outcome = ImportOutcome.AlreadyApplied;
                res.Warnings.Add("Candidate has already applied for this advertisement - skipped.");
                return res;
            }

            ImportedCandidate c = new ImportedCandidate();
            c.Cnic = cnic;

            // --- application part (needed for new and existing candidates)
            ReadApplicationPart(ctx, r, c, res);

            if (exists)
            {
                res.Outcome = ImportOutcome.ExistingCandidate;
                res.Warnings.Add("Candidate already exists - profile left unchanged, only the application is added.");
            }
            else
            {
                res.Outcome = ImportOutcome.NewCandidate;
                ReadCandidatePart(ctx, r, c, res);
                if (res.Errors.Count == 0)
                {
                    string? owner = CandidateImportDAL.GetCnicByEmail(c.Email);
                    if (owner != null && owner != cnic)
                        res.Errors.Add("E-mail \"" + c.Email + "\" already belongs to another candidate (" + owner + ").");
                    string? firstUser;
                    if (res.Errors.Count == 0 && ctx.SeenEmail.TryGetValue(c.Email, out firstUser) && firstUser != cnic)
                        res.Errors.Add("E-mail \"" + c.Email + "\" is used by another candidate (" + firstUser + ") earlier in this file.");
                    if (res.Errors.Count == 0) ctx.SeenEmail[c.Email] = cnic;
                }
            }

            if (res.Errors.Count > 0)
            {
                res.Outcome = ImportOutcome.Error;
                return res;
            }

            if (ctx.Commit)
            {
                try
                {
                    CandidateImportDAL.SaveImportedCandidate(c, !exists, ctx.Ad.AdvertisementId);
                }
                catch (Exception ex)
                {
                    res.Errors.Add("Database error, row rolled back: " + ex.Message);
                    res.Outcome = ImportOutcome.Error;
                }
            }
            return res;
        }

        private static void ReadApplicationPart(Context ctx, int r, ImportedCandidate c, ImportRowResult res)
        {
            IXLWorksheet ws = ctx.Sheet;
            ColumnMap m = ctx.Cols;

            DateTime applied;
            int ar = ReadDate(ws, r, m.DateApplied, out applied);
            if (ar == 1)
            {
                applied = applied.Date + ReadTime(ws, r, m.TimeApplied);
                if (applied.Date < ctx.Ad.PostedDate.Date || applied.Date > ctx.Ad.ExpiryDate.Date)
                    res.Warnings.Add("Date applied (" + applied.ToString("dd-MMM-yyyy") + ") is outside the advertisement period.");
            }
            else
            {
                res.Warnings.Add("Date Applied is missing or invalid - import time is used.");
                applied = DateTime.Now;
            }
            c.AppliedDate = applied;

            string remarks = ReadText(ws, r, m.Remarks);
            c.ApplicationRemarks = remarks.Length == 0 ? null : remarks;

            // optional columns: Eligibility and Comments from HR (blank / missing column = left empty)
            string eligibilityText = ReadText(ws, r, m.Eligibility);
            c.Eligibility = ApplicationEligibility.PendingReview;
            if (eligibilityText.Length > 0)
            {
                ApplicationEligibility? parsed = ParseEligibility(eligibilityText);
                if (parsed.HasValue)
                    c.Eligibility = parsed.Value;
                else
                    res.Warnings.Add("Eligibility \"" + eligibilityText + "\" is not recognised (use Eligible, Ineligible or Pending Review) - set to Pending Review.");
            }
            res.Eligibility = c.Eligibility.ToString();

            string hrComments = ReadText(ws, r, m.CommentsFromHr);
            c.CommentsFromHr = hrComments.Length > 0 ? hrComments : null;
        }

        private static void ReadCandidatePart(Context ctx, int r, ImportedCandidate c, ImportRowResult res)
        {
            IXLWorksheet ws = ctx.Sheet;
            ColumnMap m = ctx.Cols;

            string name = ReadText(ws, r, m.Name);
            if (name.Length == 0) res.Errors.Add("Name is missing.");
            c.Name = Cut(name, 150);

            string father = ReadText(ws, r, m.Father);
            if (father.Length == 0) { father = "Not Provided"; res.Warnings.Add("Father Name is missing - stored as \"Not Provided\"."); }
            c.FatherName = Cut(father, 150);

            string genderText = ReadText(ws, r, m.Gender).ToLowerInvariant();
            if (genderText == "male" || genderText == "m" || genderText == "man") c.GenderId = (int)GenderType.Male;
            else if (genderText == "female" || genderText == "f" || genderText == "woman") c.GenderId = (int)GenderType.Female;
            else res.Errors.Add("Gender \"" + genderText + "\" is not recognised (use Male or Female).");

            DateTime dob;
            int dr = ReadDate(ws, r, m.Dob, out dob);
            if (dr != 1) res.Errors.Add("Date of birth is missing or not a valid date.");
            else if (dob.Date >= DateTime.Today || dob.Year < 1930) res.Errors.Add("Date of birth (" + dob.ToString("dd-MMM-yyyy") + ") is out of range.");
            else c.Dob = dob.Date;

            string email = ReadText(ws, r, m.Email).ToLowerInvariant();
            if (!EmailRegex.IsMatch(email) || email.Length > 200) res.Errors.Add("E-mail \"" + email + "\" is missing or invalid.");
            c.Email = email;

            string domicile = ReadText(ws, r, m.Domicile);
            if (domicile.Length == 0) { domicile = "Not Provided"; res.Warnings.Add("Domicile is missing - stored as \"Not Provided\"."); }
            c.Domicile = Cut(domicile, 100);

            string religion = ReadText(ws, r, m.Religion);
            if (religion.Length == 0) { religion = "Not Provided"; res.Warnings.Add("Religion is missing - stored as \"Not Provided\"."); }
            c.Religion = Cut(religion, 50);

            string address = ReadText(ws, r, m.Address);
            if (address.Length == 0) { address = "Not Provided"; res.Warnings.Add("Address is missing - stored as \"Not Provided\"."); }
            c.Address = address;

            string disabled = ReadText(ws, r, m.Disabled);
            c.Disability = IsNegative(disabled) ? null : Cut(disabled, 100);

            c.LastSalary = ParseInt(ReadText(ws, r, m.LastSalary));
            int? expected = ParseInt(ReadText(ws, r, m.ExpectedSalary));
            c.ExpectedSalary = expected ?? 0;

            // cell numbers (one or several in the same cell)
            string cellText = ReadText(ws, r, m.Cell);
            if (cellText.Length > 0)
            {
                string[] pieces = cellText.Split(new char[] { ',', ';', '/', '|', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string piece in pieces)
                {
                    string? cell = NormalizeCell(piece);
                    if (cell == null) res.Warnings.Add("Cell number \"" + piece.Trim() + "\" is not valid and was ignored.");
                    else if (!c.Cells.Contains(cell)) c.Cells.Add(cell);
                }
            }
            if (c.Cells.Count == 0) res.Warnings.Add("No valid cell number.");

            ReadQualifications(ctx, r, c, res);
            ReadExperiences(ctx, r, c, res);
            res.QualificationsFound = c.Qualifications.Count;
            res.ExperiencesFound = c.Experiences.Count;
        }

        private static void ReadQualifications(Context ctx, int r, ImportedCandidate c, ImportRowResult res)
        {
            IXLWorksheet ws = ctx.Sheet;
            int blockNo = 0;
            foreach (int col in ctx.Cols.QualBlocks)
            {
                blockNo++;
                string institute = ReadField(ws, r, col);
                string degreeText = ReadField(ws, r, col + 3);
                string divText = ReadText(ws, r, col + 5);
                string marksText = ReadText(ws, r, col + 6);
                DateTime start, end;
                int sr = ReadDate(ws, r, col + 1, out start);
                int er = ReadDate(ws, r, col + 2, out end);
                decimal? pct = ReadPercentage(ws, r, col + 4, out bool pctInvalid);

                if (institute.Length == 0 && degreeText.Length == 0) continue; // empty block (portal fills unused blocks with N/A and 0)

                string label = "Qualification " + blockNo + (degreeText.Length > 0 ? " (" + degreeText + ")" : "");

                if (degreeText.Length == 0) { res.Warnings.Add(label + ": degree is missing - skipped."); continue; }

                // degree -> qualification.id
                int? qid = ctx.Matcher.Match(degreeText);
                if (qid == null)
                {
                    string key = DegreeMatcher.Normalize(degreeText);
                    int mapped;
                    if (ctx.ManualMap.TryGetValue(key, out mapped))
                    {
                        if (mapped < 0) { res.Warnings.Add(label + ": skipped as requested."); continue; }
                        if (mapped > 0 && ctx.Matcher.IsValidId(mapped)) qid = mapped;
                        // mapped == 0 -> kept unclassified: only the title is stored
                    }
                    else
                    {
                        RegisterUnmapped(ctx.Report, degreeText, key); // saved as unclassified unless a match is chosen
                    }
                }

                if (sr != 1) { res.Warnings.Add(label + ": start date is missing/invalid - skipped."); continue; }

                DateTime? endDate = null;
                if (er == 2) res.Warnings.Add(label + ": end date is not a valid date - left empty.");
                else if (er == 1)
                {
                    if (end.Date > start.Date) endDate = end.Date;
                    else res.Warnings.Add(label + ": end date is not after start date - left empty.");
                }

                // percentage (fall back to "obtained/total" in the Marks column)
                decimal? percentage = pct;
                if (percentage == null)
                {
                    Match mm = MarksRegex.Match(marksText);
                    if (mm.Success)
                    {
                        decimal obt = decimal.Parse(mm.Groups[1].Value, CultureInfo.InvariantCulture);
                        decimal total = decimal.Parse(mm.Groups[2].Value, CultureInfo.InvariantCulture);
                        if (total > 0 && obt <= total) percentage = Math.Round(obt * 100m / total, 2);
                    }
                }
                if (pctInvalid && percentage == null) res.Warnings.Add(label + ": percentage is not valid (must be 0-100).");

                string? division = ParseDivision(divText);
                if (division == null && percentage != null)
                    division = percentage >= 60m ? "First" : (percentage >= 45m ? "Second" : "Third");

                if (division == null) { res.Warnings.Add(label + ": no percentage or division available - skipped."); continue; }
                if (percentage == null) { percentage = 0m; res.Warnings.Add(label + ": percentage missing - stored as 0."); }

                ImportedQualification q = new ImportedQualification();
                q.QualificationId = qid;
                q.DegreeTitle = Cut(degreeText, 255);
                q.Institute = institute.Length > 0 ? Cut(institute, 200) : "Not Provided";
                q.StartDate = start.Date;
                q.EndDate = endDate;
                q.Percentage = percentage.Value;
                q.Division = division;
                c.Qualifications.Add(q);
            }
        }

        private static void ReadExperiences(Context ctx, int r, ImportedCandidate c, ImportRowResult res)
        {
            IXLWorksheet ws = ctx.Sheet;
            int blockNo = 0;
            foreach (int col in ctx.Cols.ExpBlocks)
            {
                blockNo++;
                string designation = ReadField(ws, r, col);
                string organization = ReadField(ws, r, col + 1);
                if (designation.Length == 0 && organization.Length == 0) continue;

                string label = "Experience " + blockNo + " (" + (designation.Length > 0 ? designation : organization) + ")";
                DateTime start, end;
                int sr = ReadDate(ws, r, col + 2, out start);
                int er = ReadDate(ws, r, col + 3, out end);
                if (sr != 1) { res.Warnings.Add(label + ": start date is missing/invalid - skipped."); continue; }

                DateTime? endDate = null;
                if (er == 2) res.Warnings.Add(label + ": end date is not a valid date - treated as ongoing.");
                else if (er == 1)
                {
                    if (end.Date > start.Date) endDate = end.Date;
                    else res.Warnings.Add(label + ": end date is not after start date - treated as ongoing.");
                }

                ImportedExperience e = new ImportedExperience();
                e.Designation = designation.Length > 0 ? Cut(designation, 150) : "Not Provided";
                e.Organization = organization.Length > 0 ? Cut(organization, 200) : "Not Provided";
                e.StartDate = start.Date;
                e.EndDate = endDate;
                c.Experiences.Add(e);
            }
        }

        private static void RegisterUnmapped(ImportReport report, string text, string key)
        {
            foreach (UnmappedDegree u in report.UnmappedDegrees)
            {
                if (u.Key == key) { u.Count++; return; }
            }
            UnmappedDegree n = new UnmappedDegree();
            n.Text = text;
            n.Key = key;
            n.Count = 1;
            report.UnmappedDegrees.Add(n);
        }

        // ---------------------------------------------------------------- cell helpers

        private static string ReadText(IXLWorksheet ws, int row, int col)
        {
            if (col <= 0) return "";
            IXLCell cell = ws.Cell(row, col);
            if (cell.IsEmpty()) return "";
            if (cell.DataType == XLDataType.Number)
            {
                double d = cell.GetDouble();
                if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
                return d.ToString(CultureInfo.InvariantCulture);
            }
            if (cell.DataType == XLDataType.DateTime)
            {
                return cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            return cell.GetString().Trim();
        }

        // like ReadText, but the portal's placeholders (N/A, ---, 0 ...) count as empty
        private static string ReadField(IXLWorksheet ws, int row, int col)
        {
            string t = ReadText(ws, row, col);
            string x = t.ToLowerInvariant();
            if (x == "n/a" || x == "na" || x == "-" || x == "--" || x == "---" || x == "0" || x == "nil" || x == "none" || x == "null") return "";
            return t;
        }

        // 0 = empty / open-ended ("Present"), 1 = valid, 2 = filled but not a date
        private static int ReadDate(IXLWorksheet ws, int row, int col, out DateTime value)
        {
            value = DateTime.MinValue;
            if (col <= 0) return 0;
            IXLCell cell = ws.Cell(row, col);
            if (cell.IsEmpty()) return 0;

            if (cell.DataType == XLDataType.DateTime)
            {
                value = cell.GetDateTime().Date;
                return 1;
            }
            if (cell.DataType == XLDataType.Number)
            {
                double d = cell.GetDouble();
                if (d >= 1900 && d <= 2100 && d == Math.Floor(d)) { value = new DateTime((int)d, 1, 1); return 1; } // a bare year
                if (d > 2100 && d < 80000) { value = DateTime.FromOADate(d).Date; return 1; }
                return 2;
            }

            string text = cell.GetString().Trim();
            if (text.Length == 0 || OpenEndedRegex.IsMatch(text)) return 0;
            DateTime parsed;
            if (DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out parsed))
            {
                value = parsed.Date;
                return 1;
            }
            return 2;
        }

        private static TimeSpan ReadTime(IXLWorksheet ws, int row, int col)
        {
            if (col <= 0) return TimeSpan.Zero;
            IXLCell cell = ws.Cell(row, col);
            if (cell.IsEmpty()) return TimeSpan.Zero;
            if (cell.DataType == XLDataType.TimeSpan) return cell.GetTimeSpan();
            if (cell.DataType == XLDataType.DateTime) return cell.GetDateTime().TimeOfDay;
            if (cell.DataType == XLDataType.Number)
            {
                double d = cell.GetDouble();
                return TimeSpan.FromDays(d - Math.Floor(d));
            }
            string text = cell.GetString().Trim();
            DateTime dt;
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.NoCurrentDateDefault | DateTimeStyles.AllowWhiteSpaces, out dt))
                return dt.TimeOfDay;
            TimeSpan ts;
            if (TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out ts)) return ts;
            return TimeSpan.Zero;
        }

        private static decimal? ReadPercentage(IXLWorksheet ws, int row, int col, out bool invalid)
        {
            invalid = false;
            if (col <= 0) return null;
            IXLCell cell = ws.Cell(row, col);
            if (cell.IsEmpty()) return null;

            decimal v;
            if (cell.DataType == XLDataType.Number)
            {
                v = (decimal)cell.GetDouble();
                string fmt = cell.Style.NumberFormat.Format ?? "";
                if (fmt.Contains("%")) v = v * 100m;
            }
            else
            {
                string t = cell.GetString().Replace("%", "").Replace(",", ".").Trim();
                if (t.Length == 0) return null;
                if (!decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out v)) { invalid = true; return null; }
            }
            if (v < 0 || v > 100) { invalid = true; return null; }
            return Math.Round(v, 2);
        }

        private static string? ParseDivision(string text)
        {
            string t = text.Trim().ToLowerInvariant();
            if (t.StartsWith("1st") || t.StartsWith("first") || t == "1" || t == "i") return "First";
            if (t.StartsWith("2nd") || t.StartsWith("second") || t == "2" || t == "ii") return "Second";
            if (t.StartsWith("3rd") || t.StartsWith("third") || t == "3" || t == "iii") return "Third";
            return null; // grades such as "A+" or CGPA values -> derived from the percentage instead
        }

        private static int? ParseInt(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            Match mt = NumberRegex.Match(text);
            if (!mt.Success) return null;
            decimal v;
            if (!decimal.TryParse(mt.Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out v)) return null;
            if (v < 0 || v > int.MaxValue) return null;
            return (int)Math.Round(v);
        }

        private static string? NormalizeCnic(string raw)
        {
            string digits = Regex.Replace(raw, "[^0-9]", "");
            if (digits.Length != 13) return null;
            return digits.Substring(0, 5) + "-" + digits.Substring(5, 7) + "-" + digits.Substring(12, 1);
        }

        // -> 11-digit local format 03XXXXXXXXX, or null if it does not look like a phone number
        private static string? NormalizeCell(string raw)
        {
            string d = Regex.Replace(raw, "[^0-9]", "");
            if (d.StartsWith("0092") && d.Length == 14) d = "0" + d.Substring(4);
            else if (d.StartsWith("92") && d.Length == 12) d = "0" + d.Substring(2);
            else if (d.Length == 10 && d.StartsWith("3")) d = "0" + d;
            if (d.Length == 11 && d.StartsWith("0")) return d;
            return null;
        }

        private static bool IsNegative(string text)
        {
            string t = text.Trim().ToLowerInvariant();
            return t == "" || t == "no" || t == "n" || t == "none" || t == "nil" || t == "-" || t == "--" ||
                   t == "n/a" || t == "na" || t == "0" || t == "false" || t == "not applicable";
        }

        // Eligible / Ineligible / Pending Review (also accepts Yes / No and a few spellings)
        private static ApplicationEligibility? ParseEligibility(string text)
        {
            string t = NormalizeHeader(text);
            if (t == "eligible" || t == "yes" || t == "y" || t == "true") return ApplicationEligibility.Eligible;
            if (t == "ineligible" || t == "noteligible" || t == "noneligible" || t == "no" || t == "n" || t == "false") return ApplicationEligibility.InEligible;
            if (t == "pending" || t == "pendingreview" || t == "review" || t == "underreview") return ApplicationEligibility.PendingReview;
            return null;
        }

        private static string Cut(string text, int max)
        {
            return text.Length <= max ? text : text.Substring(0, max);
        }
    }
}
