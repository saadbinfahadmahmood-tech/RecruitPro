using System.Data;
using ClosedXML.Excel;
using MySqlConnector;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;
using Row = Recruit_Pro.Business_Logic_Layer.LegacyWorkbook.Row;

namespace Recruit_Pro.Business_Logic_Layer;

public sealed class LegacyImporter
{
    private static readonly Dictionary<string, (string Table, string Id)> EntityTables = new()
    {
        ["Positions"] = ("job_position", "position_id"),
        ["Advertisements"] = ("advertisement", "advertisement_id"),
        ["Interviewers"] = ("interviewer", "interviewer_id"),
        ["Interviews"] = ("interview", "interview_id")
    };

    public LegacyImportResult Run(XLWorkbook workbook, string recruiterId, bool commit)
    {
        var result = new LegacyImportResult();
        using var connection = SqlHelper.OpenConnection();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        var batch = new Batch(connection, transaction, recruiterId, commit);

        if (batch.Find("""
            SELECT 1 FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = 'legacy_import_keys';
            """) == null)
        {
            result.Lines.Add(new("Workbook", 0, "Error", "Apply Database/2026-12-legacy-import.sql before importing."));
            return result;
        }

        var supported = LegacyWorkbook.Sheets.Select(sheet => sheet.Name).Append("Instructions").ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var worksheet in workbook.Worksheets.Where(sheet => !supported.Contains(sheet.Name)))
            result.Lines.Add(new(worksheet.Name, 0, "Error", "This worksheet is not in the import template."));

        int processed = 0;
        foreach (var definition in LegacyWorkbook.Sheets)
        {
            if (!workbook.Worksheets.TryGetWorksheet(definition.Name, out var sheet)) continue;
            var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in sheet.Row(1).CellsUsed())
            {
                string header = cell.GetString().Trim();
                if (header.Length > 0 && !columns.TryAdd(header, cell.Address.ColumnNumber))
                    result.Lines.Add(new(definition.Name, 1, "Error", $"Duplicate header: {header}."));
            }
            var missing = definition.Headers.Where(header => !columns.ContainsKey(header)).ToArray();
            if (missing.Length > 0)
            {
                result.Lines.Add(new(definition.Name, 1, "Error", $"Missing headers: {string.Join(", ", missing)}."));
                continue;
            }

            foreach (var worksheetRow in sheet.RowsUsed().Where(row => row.RowNumber() > 1))
            {
                if (++processed > LegacyWorkbook.MaxDataRows)
                {
                    result.Lines.Add(new("Workbook", 0, "Error", $"A workbook can contain up to {LegacyWorkbook.MaxDataRows:N0} data rows."));
                    return result;
                }

                try
                {
                    string? reason = batch.Process(definition.Name, new Row(worksheetRow, columns));
                    result.Lines.Add(new(definition.Name, worksheetRow.RowNumber(), reason == null ? "New" : "Existing", reason ?? ""));
                }
                catch (InvalidDataException error)
                {
                    result.Lines.Add(new(definition.Name, worksheetRow.RowNumber(), "Error", error.Message));
                }
                catch (MySqlException error) when (error.Number is 1048 or 1062 or 1264 or 1364 or 1406 or 1451 or 1452 or 3819 or 4025)
                {
                    result.Lines.Add(new(definition.Name, worksheetRow.RowNumber(), "Error",
                        "The database rejected this row. Check duplicate values, field lengths, and required records."));
                    return result;
                }
            }
        }

        if (processed == 0)
            result.Lines.Add(new("Workbook", 0, "Error", "Enter at least one data row in a template worksheet."));
        if (commit && !result.HasErrors)
        {
            transaction.Commit();
            result.Committed = true;
        }
        return result;
    }

    private sealed class Batch(MySqlConnection connection, MySqlTransaction transaction, string recruiterId, bool commit)
    {
        private readonly Dictionary<(string Entity, string Key), int> workbookKeys = [];
        private readonly HashSet<(string Sheet, string Key)> seen = [];
        private readonly HashSet<string> newCandidates = new(StringComparer.Ordinal);
        private readonly Dictionary<(int Ad, string Cnic), int> applications = [];
        private readonly Dictionary<int, int> interviewAdvertisements = [];
        private readonly HashSet<(int Interview, int Member)> assigned = [];
        private readonly HashSet<(int Interview, string Cnic)> roster = [];
        private int virtualId;

        private static MySqlParameter[] Parameters(params (string Name, object? Value)[] values) =>
            values.Select(item => SqlHelper.Param(item.Name, item.Value)).ToArray();

        public object? Find(string sql, params (string Name, object? Value)[] values)
        {
            using var command = new MySqlCommand(sql, connection, transaction);
            command.Parameters.AddRange(Parameters(values));
            object? result = command.ExecuteScalar();
            return result == DBNull.Value ? null : result;
        }

        private int? FindId(string sql, params (string Name, object? Value)[] values) =>
            Find(sql, values) is { } value ? Convert.ToInt32(value) : null;

        private void Execute(string sql, params (string Name, object? Value)[] values)
        {
            if (commit) SqlHelper.ExecuteNonQuery(connection, transaction, sql, Parameters(values));
        }

        private int Insert(string sql, params (string Name, object? Value)[] values) =>
            commit ? (int)SqlHelper.ExecuteInsert(connection, transaction, sql, Parameters(values)) : --virtualId;

        private void Unique(string sheet, string key)
        {
            if (!seen.Add((sheet, key))) throw new InvalidDataException("This workbook repeats the same record on this worksheet.");
        }

        private int? ImportKey(string sheet, string key) => FindId("""
            SELECT record_id FROM legacy_import_keys WHERE entity=@entity AND legacy_key=@key;
            """, ("@entity", sheet), ("@key", key));

        private void Remember(string sheet, string key, int id)
        {
            workbookKeys[(sheet, key)] = id;
            Execute("INSERT INTO legacy_import_keys (entity, legacy_key, record_id) VALUES (@entity,@key,@id);",
                ("@entity", sheet), ("@key", key), ("@id", id));
        }

        private bool Exists(string sheet, int id)
        {
            var (table, column) = EntityTables[sheet];
            return id < 0 || Find($"SELECT 1 FROM {table} WHERE {column}=@id;", ("@id", id)) != null;
        }

        private int Resolve(string sheet, string reference)
        {
            int? id;
            if (reference.StartsWith("id:", StringComparison.OrdinalIgnoreCase))
                id = int.TryParse(reference[3..], out int value) && value > 0 ? value : null;
            else
                id = workbookKeys.TryGetValue((sheet, reference), out int local) ? local : ImportKey(sheet, reference);

            if (id == null || !Exists(sheet, id.Value))
                throw new InvalidDataException($"Reference {reference} was not found in {sheet}. Use a workbook key or an existing id:123.");
            return id.Value;
        }

        private void CandidateExists(string cnic)
        {
            if (!newCandidates.Contains(cnic) &&
                Find("SELECT 1 FROM candidate WHERE cnic=@cnic;", ("@cnic", cnic)) == null)
                throw new InvalidDataException("This CNIC is not in Candidates or the database.");
        }

        private string? Parent(Row row, string sheet, Func<int> create)
        {
            string key = row.Text("Key", true, 100);
            if (key.StartsWith("id:", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("A new record key cannot start with id:.");
            Unique(sheet, key);

            if (ImportKey(sheet, key) is int existing)
            {
                if (!Exists(sheet, existing))
                    throw new InvalidDataException("This legacy key points to a deleted record. Use a new key to import it again.");
                workbookKeys[(sheet, key)] = existing;
                return $"Legacy key already links to ID {existing}.";
            }

            int id = create();
            Remember(sheet, key, id);
            return null;
        }

        public string? Process(string sheet, Row row) => sheet switch
        {
            "Positions" => Parent(row, sheet, () => Position(row)),
            "Advertisements" => Parent(row, sheet, () => Advertisement(row)),
            "Interviewers" => Parent(row, sheet, () => Interviewer(row)),
            "Candidates" => Candidate(row),
            "Qualifications" => ProfileHistory(row, sheet, true),
            "Experience" => ProfileHistory(row, sheet, false),
            "Applications" => Application(row),
            "Interviews" => Parent(row, sheet, () => Interview(row)),
            "Panel members" => Panel(row),
            "Interview candidates" => InterviewCandidate(row),
            "Evaluations" => Evaluation(row),
            _ => throw new InvalidOperationException()
        };

        private int Position(Row row)
        {
            var model = new Position
            {
                title = row.Text("Title", true), department = row.Text("Department", true),
                description = row.Text("Description", limit: 4000),
                gender = row.Text("Gender").Length == 0 ? null : row.Choice("Gender", GenderType.Both),
                responsibilities = row.Text("Responsibilities", limit: 4000), domicile = row.Text("Domicile"),
                starting_salary = row.Int("StartingSalary"), maximum_salary = row.Int("MaximumSalary"),
                scale = row.Text("Scale"), minimum_age = row.Int("MinimumAge"), maximum_age = row.Int("MaximumAge"),
                status = row.Choice("Status", PositionStatus.Open), remarks = row.Text("Remarks", limit: 4000)
            };
            if (model.starting_salary > model.maximum_salary || model.minimum_age > model.maximum_age)
                throw new InvalidDataException("A maximum cannot be less than its minimum.");
            foreach (int id in row.Ids("QualificationIds"))
            {
                VerifyLookup("qualifications_details", id, "QualificationIds");
                model.Qualifications.Add(new Qualification { qualification_id = id });
            }
            var cities = row.Ids("CityIds");
            foreach (int id in cities) VerifyLookup("cities", id, "CityIds");
            if (row.Int("ExperienceYears", 0, 50) is int years)
                model.Experiences.Add(new Experience { experience_years = years, experience_area = row.Text("ExperienceArea") });
            return commit ? PositionDAL.InsertPosition(connection, transaction, model, cities) : --virtualId;
        }

        private void VerifyLookup(string table, int id, string field)
        {
            if (Find($"SELECT 1 FROM {table} WHERE id=@id;", ("@id", id)) == null)
                throw new InvalidDataException($"{field} contains unknown ID {id}.");
        }

        private int Advertisement(Row row)
        {
            int positionId = Resolve("Positions", row.Text("Position", true));
            var model = new Advertisement
            {
                recruiter_id = recruiterId, posted_date = row.Date("PostedDate", true)!.Value,
                expiry_date = row.Date("ExpiryDate", true)!.Value, ipl = row.Text("IPL", true),
                hiring_criteria = row.Text("HiringCriteria", limit: 12000), remarks = row.Text("Remarks", limit: 4000)
            };
            if (model.expiry_date < model.posted_date) throw new InvalidDataException("ExpiryDate cannot be before PostedDate.");
            return commit ? AdvertisementDAL.InsertAdvertisement(connection, transaction, model, positionId) : --virtualId;
        }

        private int Interviewer(Row row)
        {
            string cnic = row.CNIC();
            var existing = FindId("SELECT interviewer_id FROM interviewer WHERE cnic=@cnic;", ("@cnic", cnic));
            if (existing.HasValue)
                throw new InvalidDataException($"An interviewer already uses this CNIC. Reference id:{existing} in Panel members.");
            Unique("Interviewer CNIC", cnic);
            var model = new Interviewer
            {
                cnic = cnic, name = row.Text("Name", true), gender = PersonGender(row),
                designation = row.Text("Designation", true), department = row.Text("Department", true),
                organization = row.Text("Organization", true), hiring_date = row.Date("HiringDate", true)!.Value, cells = row.Phones()
            };
            return commit ? InterviewerDAL.InsertInterviewer(connection, transaction, model) : --virtualId;
        }

        private string? Candidate(Row row)
        {
            string cnic = row.CNIC();
            Unique("Candidates", cnic);
            if (Find("SELECT 1 FROM candidate WHERE cnic=@cnic;", ("@cnic", cnic)) != null)
                return "Candidate already exists. Related rows can still use this CNIC.";

            var model = new Candidate
            {
                cnic = cnic, name = row.Text("Name", true), father_name = row.Text("FatherName"),
                gender = PersonGender(row), domicile = row.Text("Domicile"), religion = row.Text("Religion"),
                dob = row.Date("DateOfBirth", true)!.Value, email = row.Text("Email"), disability = row.Text("Disability"),
                address = row.Text("Address", limit: 4000), last_salary = row.Int("LastSalary"),
                expected_salary = row.Int("ExpectedSalary") ?? 0, status = row.Choice("Status", CandidateStatus.Active),
                comments = row.Text("Comments", limit: 4000), CandidateCell = row.Phones()
            };
            if (commit) CandidateDAL.InsertCandidate(connection, transaction, model);
            newCandidates.Add(cnic);
            return null;
        }

        private static GenderType PersonGender(Row row)
        {
            var gender = row.Choice("Gender", GenderType.Both, true);
            if (gender == GenderType.Both) throw new InvalidDataException("Gender must be Male or Female for a person.");
            return gender;
        }

        private string? ProfileHistory(Row row, string sheet, bool qualification)
        {
            string key = row.Text("Key", true, 100);
            Unique(sheet, key);
            string cnic = row.CNIC();
            CandidateExists(cnic);
            if (ImportKey(sheet, key).HasValue) return "Legacy history key already imported.";

            var profile = new Candidate { cnic = cnic };
            DateTime start = row.Date("StartDate", true)!.Value;
            DateTime? end = row.Date("EndDate");
            if (end < start) throw new InvalidDataException("EndDate cannot be before StartDate.");
            if (qualification)
            {
                int? id = row.Int("QualificationId", 1);
                if (id.HasValue) VerifyLookup("qualifications_details", id.Value, "QualificationId");
                profile.CandidateQualifications.Add(new Candidate_Qualification
                {
                    degree_title = row.Text("DegreeTitle", true), institute = row.Text("Institute", true),
                    start_date = start, end_date = end, percentage = row.Decimal("Percentage", 100) ?? 0,
                    division = row.Text("Division"), candidate_qualification = id.HasValue
                        ? new Qualification { qualification_id = id.Value } : null!
                });
            }
            else
            {
                profile.CandidateExperiences.Add(new Candidate_Experience
                {
                    designation = row.Text("Designation", true), organization = row.Text("Organization", true),
                    start_date = start, end_date = end
                });
            }
            if (commit) CandidateDAL.AddProfileHistory(connection, transaction, profile);
            Remember(sheet, key, 0);
            return null;
        }

        private int? ExistingApplication(int ad, string cnic) => applications.TryGetValue((ad, cnic), out int local) ? local :
            ad < 0 ? null : FindId("SELECT application_id FROM application WHERE advertisement_id=@ad AND cnic=@cnic;",
                ("@ad", ad), ("@cnic", cnic));

        private string? Application(Row row)
        {
            int ad = Resolve("Advertisements", row.Text("Advertisement", true));
            string cnic = row.CNIC();
            CandidateExists(cnic);
            Unique("Applications", $"{ad}/{cnic}");
            if (ExistingApplication(ad, cnic).HasValue) return "This candidate already applied to the advertisement.";

            int id = Insert("""
                INSERT INTO application (advertisement_id,cnic,applied_date,eligibility,remarks,comments_from_hr)
                VALUES (@ad,@cnic,@applied,@eligibility,@remarks,@comment);
                """, ("@ad", ad), ("@cnic", cnic), ("@applied", row.Date("AppliedDate", true)),
                ("@eligibility", (int)row.Choice("Eligibility", ApplicationEligibility.PendingReview)),
                ("@remarks", row.Text("Remarks", limit: 4000)), ("@comment", row.Text("HRComment", limit: 500)));
            applications[(ad, cnic)] = id;
            return null;
        }

        private int Interview(Row row)
        {
            int ad = Resolve("Advertisements", row.Text("Advertisement", true));
            var interview = new Interview { advertisement_id = ad, recruiter_id = recruiterId,
                interview_date = row.Date("InterviewDateTime", true, true)!.Value };
            int id = commit ? InterviewDAL.InsertInterview(connection, transaction, interview) : --virtualId;
            interviewAdvertisements[id] = ad;
            return id;
        }

        private bool IsAssigned(int interview, int interviewer) => assigned.Contains((interview, interviewer)) ||
            (interview > 0 && interviewer > 0 && Find("""
                SELECT 1 FROM interview_interviewer WHERE interview_id=@interview AND interviewer_id=@member;
                """, ("@interview", interview), ("@member", interviewer)) != null);

        private string? Panel(Row row)
        {
            int interview = Resolve("Interviews", row.Text("Interview", true));
            int interviewer = Resolve("Interviewers", row.Text("Interviewer", true));
            Unique("Panel members", $"{interview}/{interviewer}");
            if (IsAssigned(interview, interviewer)) return "Interviewer is already on this panel.";
            if (interview > 0 && interviewer > 0 && CeoDAL.IsAssignedCeo(connection, transaction, interview, interviewer))
                throw new InvalidDataException("The assigned CEO belongs to the final stage, separately from the initial panel.");
            if (interview > 0 && CeoDAL.HasDecision(connection, transaction, interview))
                throw new InvalidDataException("The initial panel is locked after a final CEO decision.");
            if (commit) InterviewDAL.AssignInterviewer(connection, transaction, interview, interviewer);
            assigned.Add((interview, interviewer));
            return null;
        }

        private bool IsOnRoster(int interview, string cnic) => roster.Contains((interview, cnic)) ||
            (interview > 0 && Find("SELECT 1 FROM candidate_interview WHERE interview_id=@id AND cnic=@cnic;",
                ("@id", interview), ("@cnic", cnic)) != null);

        private string? InterviewCandidate(Row row)
        {
            int interview = Resolve("Interviews", row.Text("Interview", true));
            string cnic = row.CNIC();
            CandidateExists(cnic);
            Unique("Interview candidates", $"{interview}/{cnic}");
            if (IsOnRoster(interview, cnic)) return "Candidate is already on this interview roster.";
            int ad = interviewAdvertisements.TryGetValue(interview, out int local) ? local :
                FindId("SELECT advertisement_id FROM interview WHERE interview_id=@id;", ("@id", interview))!.Value;
            int application = ExistingApplication(ad, cnic) ??
                throw new InvalidDataException("The candidate needs an application for this interview’s advertisement.");
            string decision = TextChoice(row, "Decision", "Pending", "Pending", "Hired", "Rejected");
            if (interview > 0 && decision != "Pending" &&
                Find("SELECT 1 FROM interview_ceo WHERE interview_id=@id;", ("@id", interview)) != null)
                throw new InvalidDataException("Use the assigned CEO to decide candidates in this interview.");
            var hiringDate = row.Date("HiringDate");
            if (hiringDate.HasValue && decision != "Hired") throw new InvalidDataException("HiringDate requires a Hired decision.");
            var attendance = row.Choice("Attendance", AttendanceStatus.Absent);
            Execute("""
                INSERT INTO candidate_interview (interview_id,cnic,application_id,attendance_status,status,hiring_date)
                VALUES (@interview,@cnic,@application,@attendance,@decision,@hiring);
                """, ("@interview", interview), ("@cnic", cnic), ("@application", application),
                ("@attendance", (int)attendance), ("@decision", decision), ("@hiring", hiringDate));
            roster.Add((interview, cnic));
            return null;
        }

        private string? Evaluation(Row row)
        {
            int interview = Resolve("Interviews", row.Text("Interview", true));
            int interviewer = Resolve("Interviewers", row.Text("Interviewer", true));
            string cnic = row.CNIC();
            Unique("Evaluations", $"{interview}/{cnic}/{interviewer}");
            if (!IsOnRoster(interview, cnic)) throw new InvalidDataException("The candidate must be on this interview’s roster.");
            if (!IsAssigned(interview, interviewer)) throw new InvalidDataException("The interviewer must be assigned to this interview’s panel.");
            if (interview > 0 && CeoDAL.HasDecision(connection, transaction, interview, cnic))
                throw new InvalidDataException("This candidate’s panel evaluation is locked after a final CEO decision.");
            if (interview > 0 && interviewer > 0 && Find("""
                SELECT 1 FROM interview_evaluation WHERE interview_id=@i AND cnic=@cnic AND interviewer_id=@member;
                """, ("@i", interview), ("@cnic", cnic), ("@member", interviewer)) != null)
                return "This panel member already evaluated this candidate in this interview.";

            var model = new Interview_Evaluation
            {
                interview_id = interview, interviewer_id = interviewer, cnic = cnic,
                remarks = row.Choice("Recommendation", EvaluationRemarks.DecisionPending),
                status = TextChoice(row, "Status", "Final", "Draft", "Final"), comments = row.Text("Comments", limit: 1000),
                score = new Evaluation_Score
                {
                    qualification_marks = row.Int("Qualification", 0, 10, true)!.Value,
                    experience_marks = row.Int("Experience", 0, 10, true)!.Value,
                    administrative_marks = row.Int("Administrative", 0, 15, true)!.Value,
                    general_knowledge_marks = row.Int("Knowledge", 0, 5, true)!.Value,
                    physical_appearance_marks = row.Int("Appearance", 0, 5, true)!.Value,
                    communication_marks = row.Int("Communication", 0, 5, true)!.Value
                }
            };
            if (commit) InterviewDAL.SaveEvaluation(connection, transaction, model);
            return null;
        }

        private static string TextChoice(Row row, string field, string defaultValue, params string[] options)
        {
            string text = row.Text(field);
            if (text.Length == 0) return defaultValue;
            return options.FirstOrDefault(option => option.Equals(text, StringComparison.OrdinalIgnoreCase)) ??
                throw new InvalidDataException($"{field} must be one of {string.Join(", ", options)}.");
        }
    }
}
