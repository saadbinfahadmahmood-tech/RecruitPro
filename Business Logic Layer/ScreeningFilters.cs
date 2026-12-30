using System.Globalization;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;

namespace Recruit_Pro.Business_Logic_Layer;

public static class ScreeningFilters
{
    public sealed record Field(string Key, string Label, string Group, string Type,
        Func<Records, IEnumerable<object>> Source, Func<object, object?> Read);

    public sealed class Records(Application application, DateTime closingDate, string hiringCriteria)
    {
        private Candidate? profile;
        private List<Candidate_Qualification>? qualifications;
        private List<Candidate_Experience>? experience;
        private List<Candidate_Interview>? interviews;
        private List<Interview_Evaluation>? evaluations;
        private List<string>? phoneNumbers;
        private List<Application>? applicationHistory;
        private (string Reason, DateTime? Date)? blacklist;
        private bool blacklistLoaded;

        public Application Application => application;
        public DateTime ClosingDate => closingDate;
        public ScreeningReview? OllamaReview => AdvertisementScreening.Read(application.screening_review_json, hiringCriteria);
        public Candidate? Profile => profile ??= CandidateDAL.GetCandidateRecord(application.cnic);
        public List<Candidate_Qualification> Qualifications => qualifications ??= CandidateDAL.GetCandidateQualificationsByCNIC(application.cnic);
        public List<Candidate_Experience> Experience => experience ??= CandidateDAL.GetCandidateExperiencesByCNIC(application.cnic);
        public List<Candidate_Interview> Interviews => interviews ??= CandidateDAL.GetCandidateInterviewsByCNIC(application.cnic);
        public List<Interview_Evaluation> Evaluations => evaluations ??= CandidateDAL.GetCandidateInterviewsEvaluationsByCNIC(application.cnic);
        public List<string> PhoneNumbers => phoneNumbers ??= CandidateDAL.GetCandidateCellsByCNIC(application.cnic);
        public List<Application> ApplicationHistory => applicationHistory ??= CandidateDAL.GetCandidateApplicationsByCNIC(application.cnic);

        public (string Reason, DateTime? Date)? Blacklist
        {
            get
            {
                if (!blacklistLoaded)
                {
                    blacklist = CandidateDAL.GetBlacklistDetails(application.cnic);
                    blacklistLoaded = true;
                }
                return blacklist;
            }
        }
    }

    private static Field For<T>(string key, string label, string group, string type,
        Func<Records, IEnumerable<T>> source, Func<T, object?> read) where T : class =>
        new(key, label, group, type, records => source(records), item => read((T)item));

    private static Field Profile(string key, string label, string type, Func<Candidate, object?> read) =>
        For<Candidate>(key, label, "Candidate profile", type, r => r.Profile is Candidate c ? [c] : [], read);

    private static Field App(string key, string label, string type, Func<Application, object?> read) =>
        For<Application>(key, label, "Selected application", type, r => [r.Application], read);

    private static Field Qualification(string key, string label, string type, Func<Candidate_Qualification, object?> read) =>
        For<Candidate_Qualification>(key, label, "Qualifications", type, r => r.Qualifications, read);

    private static Field Job(string key, string label, string type, Func<Candidate_Experience, object?> read) =>
        For<Candidate_Experience>(key, label, "Work experience", type, r => r.Experience, read);

    private static Field Interview(string key, string label, string type, Func<Candidate_Interview, object?> read) =>
        For<Candidate_Interview>(key, label, "Interview history", type, r => r.Interviews, read);

    private static Field Evaluation(string key, string label, string type, Func<Interview_Evaluation, object?> read) =>
        For<Interview_Evaluation>(key, label, "Evaluation history", type, r => r.Evaluations, read);

    public static IReadOnlyList<Field> Fields { get; } =
    [
        Profile("name", "Candidate name", "text", c => c.name),
        Profile("cnic", "CNIC", "text", c => c.cnic),
        Profile("fatherName", "Father's name", "text", c => c.father_name),
        Profile("gender", "Gender", "text", c => c.gender),
        Profile("domicile", "Domicile", "text", c => c.domicile),
        Profile("religion", "Religion", "text", c => c.religion),
        Profile("dob", "Date of birth", "date", c => c.dob),
        Profile("email", "Email", "text", c => c.email),
        Profile("disability", "Disability", "text", c => c.disability),
        Profile("address", "Address", "text", c => c.address),
        Profile("lastSalary", "Last salary", "number", c => c.last_salary),
        Profile("expectedSalary", "Expected salary", "number", c => c.expected_salary),
        Profile("status", "Candidate status", "text", c => c.status),
        Profile("comments", "Candidate comments", "text", c => c.comments),
        For<string>("phone", "Phone number", "Phone numbers", "text", r => r.PhoneNumbers, phone => phone),
        For<Records>("age", "Age at closing date", "Calculated totals", "number", r => [r],
            r => r.Profile is { } c && c.dob > DateTime.MinValue && r.ClosingDate >= c.dob
                ? ScreeningEngine.CalculateAge(c.dob, r.ClosingDate) : null),
        For<Records>("experienceYears", "Total years of experience", "Calculated totals", "number", r => [r],
            r => Math.Round(ExperienceCalculator.ToYears(
                ExperienceCalculator.Calculate(r.Experience, "", r.ClosingDate)), 2)),
        App("applicationId", "Application ID", "number", a => a.application_id),
        App("advertisementId", "Advertisement ID", "number", a => a.advertisement_id),
        App("applied", "Application date", "date", a => a.applied_date),
        App("eligibility", "HR eligibility", "text", a => (a.eligibility ?? ApplicationEligibility.PendingReview) switch
        {
            ApplicationEligibility.Eligible => "Eligible",
            ApplicationEligibility.InEligible => "Not eligible",
            _ => "Pending review"
        }),
        App("remarks", "Application remarks and screening evidence", "text", a => a.remarks),
        App("hrComment", "HR comment", "text", a => a.comments_from_hr),
        For<Records>("ollamaResult", "Intelligent Screening result", "Intelligent Screening", "text", r => [r], r => r.OllamaReview?.Result),
        For<Records>("blacklistReason", "Blacklist reason", "Blacklist history", "text", r => [r], r => r.Blacklist?.Reason),
        For<Records>("blacklistDate", "Blacklist date", "Blacklist history", "date", r => [r], r => r.Blacklist?.Date),
        For<Application>("historyAd", "Advertisement title", "Application history", "text", r => r.ApplicationHistory, a => a.Advertisement?.Position?.title),
        For<Application>("historyApplied", "Application date", "Application history", "date", r => r.ApplicationHistory, a => a.applied_date),
        For<Application>("historyRemarks", "Application remarks", "Application history", "text", r => r.ApplicationHistory, a => a.remarks),
        For<Application>("historyDecision", "HR eligibility", "Application history", "text", r => r.ApplicationHistory, a => a.eligibility),
        For<Application>("historyHrComment", "HR comment", "Application history", "text", r => r.ApplicationHistory, a => a.comments_from_hr),
        Qualification("degreeTitle", "Degree title as recorded", "text", q => q.degree_title),
        Qualification("degree", "Classified qualification", "text", q => q.candidate_qualification?.qualification),
        Qualification("degreeLevel", "Qualification level", "text", q => q.candidate_qualification?.qualification_level),
        Qualification("degreeArea", "Qualification area", "text", q => q.candidate_qualification?.qualification_area),
        Qualification("institute", "Institute", "text", q => q.institute),
        Qualification("qualificationStart", "Qualification start date", "date", q => q.start_date),
        Qualification("qualificationEnd", "Qualification end date", "date", q => q.end_date),
        Qualification("percentage", "Percentage", "number", q => q.percentage),
        Qualification("division", "Division", "text", q => q.division),
        Job("designation", "Designation", "text", e => e.designation),
        Job("organization", "Organization", "text", e => e.organization),
        Job("experienceStart", "Job start date", "date", e => e.start_date),
        Job("experienceEnd", "Job end date", "date", e => e.end_date),
        Interview("interviewId", "Interview ID", "number", i => i.interview_id),
        Interview("interviewDate", "Interview date", "date", i => i.interview.interview_date),
        Interview("attendance", "Attendance", "text", i => i.attendance_status),
        Interview("interviewDecision", "Interview decision", "text", i => i.status),
        Interview("hiringDate", "Hiring date", "date", i => i.hiring_date),
        Evaluation("evaluator", "Interviewer name", "text", e => e.interviewer_name),
        Evaluation("evaluationStatus", "Evaluation status", "text", e => e.status),
        Evaluation("recommendation", "Evaluation recommendation", "text", e => e.remarks),
        Evaluation("evaluationComments", "Evaluation comments", "text", e => e.comments),
        Evaluation("totalMarks", "Total score", "number", e => e.score.Total),
        Evaluation("qualificationMarks", "Qualification score", "number", e => e.score.qualification_marks),
        Evaluation("experienceMarks", "Experience score", "number", e => e.score.experience_marks),
        Evaluation("administrativeMarks", "Administrative score", "number", e => e.score.administrative_marks),
        Evaluation("knowledgeMarks", "General knowledge score", "number", e => e.score.general_knowledge_marks),
        Evaluation("appearanceMarks", "Appearance score", "number", e => e.score.physical_appearance_marks),
        Evaluation("communicationMarks", "Communication score", "number", e => e.score.communication_marks)
    ];

    // Administrative sorting by recorded fields, never a computed candidate suitability rank.
    private static readonly HashSet<string> SortKeys = new(StringComparer.Ordinal)
    {
        "name", "applicationId", "applied", "eligibility", "status", "experienceYears",
        "degreeTitle", "degree", "degreeLevel", "degreeArea", "institute", "qualificationStart",
        "qualificationEnd", "percentage", "division", "designation", "organization", "experienceStart", "experienceEnd",
        "interviewId", "interviewDate", "attendance", "interviewDecision", "hiringDate", "evaluationStatus"
    };
    public static IReadOnlyList<Field> SortFields { get; } = Fields.Where(f => SortKeys.Contains(f.Key)).ToList();

    public static List<Application> Sort(IEnumerable<Application> applications, ScreeningFilterRequest request, DateTime closingDate, string criteria)
    {
        // Keep compatibility with older requests that send the three single-sort fields.
        var levels = request.SortLevels is { Count: > 0 } ? request.SortLevels :
            new List<ScreeningSortLevel> { new() { Field = request.SortField, Direction = request.SortDirection, Value = request.SortValue } };
        if (levels.Count > 5)
            throw new ArgumentException("Choose at most five sort levels.");

        var specifications = new List<(Field Field, ScreeningSortLevel Level, IComparer<object?> Comparer)>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var level in levels)
        {
            if (level == null) throw new ArgumentException("Invalid sort level.");
            var field = SortFields.FirstOrDefault(f => f.Key == level.Field);
            if (field == null || level.Direction is not ("asc" or "desc") || level.Value is not ("lowest" or "highest"))
                throw new ArgumentException("Choose a valid sort field, direction and record selection.");
            if (!used.Add(field.Key)) throw new ArgumentException("Choose a different field for each sort level.");
            var comparer = Comparer<object?>.Create((a, b) => field.Type switch
            {
                "number" => Convert.ToDecimal(a, CultureInfo.InvariantCulture).CompareTo(Convert.ToDecimal(b, CultureInfo.InvariantCulture)),
                "date" => ((DateTime)a!).CompareTo((DateTime)b!),
                _ => StringComparer.OrdinalIgnoreCase.Compare(a?.ToString(), b?.ToString())
            });
            specifications.Add((field, level, comparer));
        }

        // Compute each key once, sharing the lazy-loaded records across all levels.
        var keyed = applications.Select(a =>
        {
            var records = new Records(a, closingDate, criteria);
            var keys = new object?[specifications.Count];
            for (int i = 0; i < specifications.Count; i++)
            {
                var (field, level, comparer) = specifications[i];
                IEnumerable<object?> rawValues = field.Key == "name" ? new object?[] { a.candidate_name } :
                    field.Key == "experienceYears" && !records.Experience.Any(e => e.start_date > DateTime.MinValue && e.start_date <= closingDate && (!e.end_date.HasValue || e.end_date.Value >= e.start_date)) ? Array.Empty<object?>() :
                    field.Source(records).Select(field.Read);
                object? best = null;
                foreach (var value in rawValues)
                {
                    if (value is null || value is DateTime d && d == DateTime.MinValue || value is string s && string.IsNullOrWhiteSpace(s)) continue;
                    if (best is null || (level.Value == "highest" ? comparer.Compare(value, best) > 0 : comparer.Compare(value, best) < 0))
                        best = value;
                }
                keys[i] = best;
            }
            return (Application: a, Keys: keys);
        }).ToList();

        keyed.Sort((left, right) =>
        {
            for (int i = 0; i < specifications.Count; i++)
            {
                var a = left.Keys[i];
                var b = right.Keys[i];
                // Missing values always go last at each level, in either direction.
                if (a is null && b is null) continue;
                if (a is null) return 1;
                if (b is null) return -1;
                var (_, level, comparer) = specifications[i];
                int comparison = level.Direction == "desc" ? comparer.Compare(b, a) : comparer.Compare(a, b);
                if (comparison != 0) return comparison;
            }
            // Deterministic final tie-breaker.
            return left.Application.application_id.CompareTo(right.Application.application_id);
        });
        return keyed.Select(x => x.Application).ToList();
    }

    private sealed record Rule(Field Field, Func<object?, bool> Matches);
    private static readonly IReadOnlyDictionary<string, Field> FieldsByKey = Fields.ToDictionary(f => f.Key);

    public static Func<Application, bool> CreatePredicate(ScreeningFilterRequest request, DateTime closingDate, string hiringCriteria)
    {
        if (request.Filters.Count > 20 || request.Match is not ("all" or "any"))
            throw new ArgumentException("Use up to 20 filters and select a match mode.");

        var rules = new List<Rule>();
        foreach (var filter in request.Filters)
        {
            if (string.IsNullOrWhiteSpace(filter.Field) && string.IsNullOrWhiteSpace(filter.Value)) continue;
            if (!FieldsByKey.TryGetValue(filter.Field, out var field))
                throw new ArgumentException("Choose a candidate field for each filter.");
            rules.Add(new Rule(field, BuildComparison(field, filter.Operator, filter.Value?.Trim())));
        }

        var groups = rules.GroupBy(rule => rule.Field.Group).Select(group => group.ToArray()).ToArray();
        return application =>
        {
            if (groups.Length == 0) return true;
            var records = new Records(application, closingDate, hiringCriteria);
            return request.Match == "any"
                ? rules.Any(rule => MatchGroup([rule], records))
                : groups.All(group => MatchGroup(group, records));
        };
    }

    private static bool MatchGroup(Rule[] rules, Records records)
    {
        var items = rules[0].Field.Source(records).ToList();
        return items.Count == 0
            ? rules.All(rule => rule.Matches(null))
            : items.Any(item => rules.All(rule => rule.Matches(rule.Field.Read(item))));
    }

    private static Func<object?, bool> BuildComparison(Field field, string op, string? value)
    {
        static bool Missing(object? data) => data is null || data is DateTime date && date == DateTime.MinValue ||
            data is string text && string.IsNullOrWhiteSpace(text);

        if (op == "missing") return Missing;
        if (op == "present") return data => !Missing(data);
        if (string.IsNullOrWhiteSpace(value) || value.Length > 300)
            throw new ArgumentException($"Enter a value of up to 300 characters for {field.Label}.");

        if (field.Type == "text" && op is "contains" or "equals")
        {
            return data => !Missing(data) && (op == "contains"
                ? data!.ToString()!.Contains(value, StringComparison.OrdinalIgnoreCase)
                : string.Equals(data!.ToString(), value, StringComparison.OrdinalIgnoreCase));
        }

        if (op is "equals" or "minimum" or "maximum")
        {
            if (field.Type == "date" && DateTime.TryParseExact(value, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return data => data is DateTime actual && !Missing(actual) && Compare(actual.Date.CompareTo(date), op);

            if (field.Type == "number" && decimal.TryParse(value, NumberStyles.Float,
                CultureInfo.InvariantCulture, out var number))
                return data => !Missing(data) && Compare(Convert.ToDecimal(data, CultureInfo.InvariantCulture).CompareTo(number), op);
        }

        throw new ArgumentException($"Choose a valid comparison and value for {field.Label}.");
    }

    private static bool Compare(int comparison, string op) =>
        op == "equals" ? comparison == 0 : op == "minimum" ? comparison >= 0 : comparison <= 0;
}
