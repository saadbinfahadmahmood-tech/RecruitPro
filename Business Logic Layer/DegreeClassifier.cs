
using System.Text;
using System.Text.Json;
using Recruit_Pro.Models;

namespace Recruit_Pro.Business_Logic_Layer
{
    // Asks the LLM which qualification (from YOUR qualification table) a typed degree title belongs to.
    // It only produces SUGGESTIONS: they are pre-selected on the preview page and nothing is saved
    // until the user confirms. Answers are validated against the real ids, so a hallucinated id is ignored.
    public class DegreeClassifier
    {
        private readonly OllamaClient _ollama;
        private const int ShortlistSize = 25;

        public DegreeClassifier(OllamaClient ollama)
        {
            _ollama = ollama;
        }

        public bool Enabled
        {
            get { return _ollama.Enabled; }
        }

        // Fills the Suggested* fields of every item. Returns a short status message for the page.
        public async Task<string> SuggestAsync(List<UnmappedDegree> items, List<QualificationOption> options,
                                               List<LookupOption> levels, List<LookupOption> areas)
        {
            HashSet<int> validIds = new HashSet<int>();
            foreach (QualificationOption o in options) validIds.Add(o.Id);
            HashSet<int> validLevels = new HashSet<int>();
            foreach (LookupOption l in levels) validLevels.Add(l.Id);
            HashSet<int> validAreas = new HashSet<int>();
            foreach (LookupOption a in areas) validAreas.Add(a.Id);

            string system = "You classify degree titles typed by job applicants in Pakistan into a fixed list of qualifications. " +
                            "Answer with one JSON object only.";
            string levelText = JoinLookup(levels);
            string areaText = JoinLookup(areas);

            int done = 0, failed = 0;
            SemaphoreSlim gate = new SemaphoreSlim(3);
            List<Task> tasks = new List<Task>();
            foreach (UnmappedDegree item in items)
            {
                UnmappedDegree current = item;
                tasks.Add(Task.Run(async () =>
                {
                    await gate.WaitAsync();
                    try
                    {
                        string prompt = BuildPrompt(current.Text, Shortlist(current.Text, options), levelText, areaText);
                        string? answer = await _ollama.ChatJsonAsync(system, prompt);
                        if (answer == null) { Interlocked.Increment(ref failed); return; }
                        if (Apply(current, answer, validIds, validLevels, validAreas)) Interlocked.Increment(ref done);
                        else Interlocked.Increment(ref failed);
                    }
                    catch (Exception)
                    {
                        Interlocked.Increment(ref failed);
                    }
                    finally
                    {
                        gate.Release();
                    }
                }));
            }
            await Task.WhenAll(tasks);

            if (failed == items.Count && items.Count > 0)
                return "The AI assistant (Ollama) could not be reached - please choose the matches manually.";
            string msg = "AI suggestions were prepared for " + done + " of " + items.Count + " degree names. Please review them before confirming.";
            return msg;
        }

        private static string JoinLookup(List<LookupOption> list)
        {
            StringBuilder sb = new StringBuilder();
            foreach (LookupOption l in list)
            {
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(l.Id).Append('=').Append(l.Name);
            }
            return sb.ToString();
        }

        private static string BuildPrompt(string degreeText, List<QualificationOption> shortlist, string levelText, string areaText)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Applicant's degree title: \"" + degreeText + "\"");
            sb.AppendLine();
            sb.AppendLine("Qualifications you may choose from (id | name):");
            foreach (QualificationOption q in shortlist) sb.AppendLine(q.Id + " | " + q.Name);
            sb.AppendLine();
            sb.AppendLine("Rules:");
            sb.AppendLine("- Pick an id only if the title IS that qualification. Abbreviations, spelling variants, \"(Hons)\" and a specialisation in brackets still count (e.g. \"MBA (Marketing)\" is an MBA).");
            sb.AppendLine("- Matric = Secondary School Certificate; FSc, FA, ICS, I.Com = Higher Secondary Certificate (Intermediate).");
            sb.AppendLine("- If none of the listed qualifications is the same thing, set \"id\" to null and propose a NEW qualification with a clean standard name, a level_id and an area_id.");
            sb.AppendLine("- Levels: " + levelText);
            sb.AppendLine("- Areas: " + areaText);
            sb.AppendLine();
            sb.AppendLine("Reply as JSON: {\"id\": number or null, \"new_name\": string or null, \"level_id\": number or null, \"area_id\": number or null, \"reason\": \"max 15 words\"}");
            return sb.ToString();
        }

        // keeps the prompt small (fast on a local model): all school/diploma level entries + best word overlaps
        private static List<QualificationOption> Shortlist(string text, List<QualificationOption> options)
        {
            HashSet<string> words = Tokens(text);
            List<QualificationOption> result = new List<QualificationOption>();
            List<KeyValuePair<int, QualificationOption>> scored = new List<KeyValuePair<int, QualificationOption>>();

            foreach (QualificationOption q in options)
            {
                if (q.LevelId <= 3) { result.Add(q); continue; }
                int score = 0;
                foreach (string w in Tokens(q.Name))
                {
                    if (words.Contains(w)) score++;
                }
                if (score > 0) scored.Add(new KeyValuePair<int, QualificationOption>(score, q));
            }
            scored.Sort(delegate (KeyValuePair<int, QualificationOption> a, KeyValuePair<int, QualificationOption> b)
            {
                return b.Key.CompareTo(a.Key);
            });
            for (int i = 0; i < scored.Count && i < ShortlistSize; i++) result.Add(scored[i].Value);
            return result;
        }

        private static HashSet<string> Tokens(string text)
        {
            HashSet<string> set = new HashSet<string>();
            string norm = DegreeMatcher.Normalize(text);
            foreach (string w in norm.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (w.Length < 3 || w == "the" || w == "and" || w == "hons" || w == "degree") continue;
                set.Add(w.EndsWith("s") ? w.Substring(0, w.Length - 1) : w);
            }
            return set;
        }

        private static bool Apply(UnmappedDegree item, string json, HashSet<int> ids, HashSet<int> levels, HashSet<int> areas)
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    JsonElement root = doc.RootElement;
                    int? id = ReadInt(root, "id");
                    if (id != null && ids.Contains(id.Value)) item.SuggestedId = id;

                    if (item.SuggestedId == null)
                    {
                        string? name = root.TryGetProperty("new_name", out JsonElement n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            item.SuggestedNewName = name.Trim().Length > 200 ? name.Trim().Substring(0, 200) : name.Trim();
                            int? lv = ReadInt(root, "level_id");
                            int? ar = ReadInt(root, "area_id");
                            if (lv != null && levels.Contains(lv.Value)) item.SuggestedLevelId = lv;
                            if (ar != null && areas.Contains(ar.Value)) item.SuggestedAreaId = ar;
                        }
                    }
                    if (root.TryGetProperty("reason", out JsonElement r) && r.ValueKind == JsonValueKind.String)
                    {
                        string reason = r.GetString() ?? "";
                        item.Reason = reason.Length > 150 ? reason.Substring(0, 150) : reason;
                    }
                    return item.SuggestedId != null || item.SuggestedNewName != null;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static int? ReadInt(JsonElement root, string name)
        {
            JsonElement e;
            if (!root.TryGetProperty(name, out e)) return null;
            if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int v)) return v;
            if (e.ValueKind == JsonValueKind.String && int.TryParse(e.GetString(), out int v2)) return v2;
            return null;
        }
    }
}
