using System.Text;
using Recruit_Pro.Models;

namespace Recruit_Pro.Business_Logic_Layer
{
    // Maps free-text degree names from the Excel sheet ("Matric", "FSc", "BS CS", "MBA" ...)
    // to rows of the `qualification` table. Nothing is hard-coded by ID: everything is looked up
    // by name from the database, so it keeps working if IDs change.
    public class DegreeMatcher
    {
        private readonly Dictionary<string, int> _byKey = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _byCompactKey = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _idByFullName = new Dictionary<string, int>();
        private readonly HashSet<int> _validIds = new HashSet<int>();

        private static readonly string[,] PrefixExpansions = new string[,]
        {
            { "bs ", "bachelor of science in " },
            { "bsc ", "bachelor of science in " },
            { "b sc ", "bachelor of science in " },
            { "ms ", "master of science in " },
            { "msc ", "master of science in " },
            { "m sc ", "master of science in " },
            { "ba ", "bachelor of arts in " },
            { "b a ", "bachelor of arts in " },
            { "ma ", "master of arts in " },
            { "m a ", "master of arts in " }
        };

        private static readonly string[,] AreaAbbreviations = new string[,]
        {
            { "cs", "computer science" },
            { "it", "information technology" },
            { "se", "software engineering" },
            { "ai", "artificial intelligence" },
            { "ds", "data science" },
            { "ee", "electrical engineering" },
            { "me", "mechanical engineering" }
        };

        public DegreeMatcher(List<QualificationOption> options)
        {
            foreach (QualificationOption q in options)
            {
                _validIds.Add(q.Id);
                string full = Normalize(q.Name);
                if (!_idByFullName.ContainsKey(full)) _idByFullName[full] = q.Id;

                AddKey(full, q.Id, false);
                AddKey(Normalize(RemoveParenthetical(q.Name)), q.Id, false);
                string inside = GetParenthetical(q.Name);
                if (inside.Length > 0) AddKey(Normalize(inside), q.Id, false);
            }

            AddAlias("Secondary School Certificate (Matriculation)",
                "matric", "matriculation", "metric", "ssc", "10th", "10th class", "secondary school certificate", "sslc");
            AddAlias("Higher Secondary Certificate (Intermediate)",
                "intermediate", "inter", "hssc", "fa", "fsc", "ics", "icom", "ia", "12th", "12th class",
                "higher secondary", "higher secondary school certificate", "hsc", "fsc pre engineering", "fsc pre medical",
                "pre engineering", "pre medical");
            AddAlias("GCE Advanced Level (A-Levels)", "a level", "a levels", "gce a level", "advanced level");
            AddAlias("Diploma in Engineering", "dae", "diploma of associate engineer", "diploma associate engineer");
            AddAlias("Bachelor of Engineering", "be", "beng");
            AddAlias("Master of Engineering", "meng");
            AddAlias("Bachelor of Science in Computer Science", "bscs", "bcs");
            AddAlias("Bachelor of Science in Information Technology", "bsit");
            AddAlias("Bachelor of Software Engineering", "bsse", "bse");
            AddAlias("Master of Science in Computer Science", "mscs", "mcs");
        }

        // mappings the user confirmed in earlier imports (qualification_alias table)
        public void AddSavedAliases(Dictionary<string, int> aliases)
        {
            foreach (KeyValuePair<string, int> kv in aliases)
            {
                if (_validIds.Contains(kv.Value)) AddKey(kv.Key, kv.Value, true);
            }
        }

        public bool IsValidId(int id)
        {
            return _validIds.Contains(id);
        }

        public int? Match(string degreeText)
        {
            string key = Normalize(degreeText);
            if (key.Length == 0) return null;

            int id;
            if (_byKey.TryGetValue(key, out id)) return id;
            if (_byCompactKey.TryGetValue(key.Replace(" ", ""), out id)) return id;

            string? expanded = ExpandPrefix(key);
            if (expanded != null && _byKey.TryGetValue(expanded, out id)) return id;

            return null;
        }

        // lower-case, dots/apostrophes dropped, other punctuation -> space, spaces collapsed
        public static string Normalize(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char ch in text.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                else if (ch == '.' || ch == '\'' || ch == '\u2019') { }
                else sb.Append(' ');
            }
            string[] parts = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", parts);
        }

        private string? ExpandPrefix(string key)
        {
            for (int i = 0; i < PrefixExpansions.GetLength(0); i++)
            {
                string prefix = PrefixExpansions[i, 0];
                if (key.StartsWith(prefix))
                {
                    string rest = key.Substring(prefix.Length).Trim();
                    if (rest.StartsWith("in ")) rest = rest.Substring(3).Trim();
                    for (int j = 0; j < AreaAbbreviations.GetLength(0); j++)
                    {
                        if (rest == AreaAbbreviations[j, 0]) rest = AreaAbbreviations[j, 1];
                    }
                    return PrefixExpansions[i, 1] + rest;
                }
            }
            return null;
        }

        private void AddAlias(string canonicalName, params string[] aliases)
        {
            int id;
            if (!_idByFullName.TryGetValue(Normalize(canonicalName), out id)) return;
            foreach (string alias in aliases)
            {
                AddKey(Normalize(alias), id, true);
            }
        }

        private void AddKey(string key, int id, bool overwrite)
        {
            if (key.Length == 0) return;
            if (overwrite || !_byKey.ContainsKey(key)) _byKey[key] = id;
            string compact = key.Replace(" ", "");
            if (overwrite || !_byCompactKey.ContainsKey(compact)) _byCompactKey[compact] = id;
        }

        private static string RemoveParenthetical(string text)
        {
            int open = text.IndexOf('(');
            int close = text.IndexOf(')');
            if (open >= 0 && close > open) return text.Remove(open, close - open + 1);
            return text;
        }

        private static string GetParenthetical(string text)
        {
            int open = text.IndexOf('(');
            int close = text.IndexOf(')');
            if (open >= 0 && close > open) return text.Substring(open + 1, close - open - 1);
            return "";
        }
    }
}
