using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Registry.Database;
using Registry.Search;
using Dapper;

namespace Registry.API.Services
{
    public interface IChatService
    {
        Task<string> GetAnswerAsync(string question);
    }

    public class ChatService : IChatService
    {
        private readonly DatabaseManager _db;
        private readonly SearchService _search;

        public ChatService(DatabaseManager db, SearchService search)
        {
            _db = db;
            _search = search;
        }

        public async Task<string> GetAnswerAsync(string question)
        {
            if (string.IsNullOrWhiteSpace(question))
                return "Please ask a question.";

            // 1. Get the most recently imported evidence
            Guid? latestEvidenceId = null;
            using (var conn = _db.GetConnection())
            {
                await conn.OpenAsync();
                var evidence = await conn.QueryFirstOrDefaultAsync<dynamic>("SELECT Id FROM Evidence ORDER BY ImportedAt DESC LIMIT 1");
                if (evidence != null)
                {
                    latestEvidenceId = Guid.Parse((string)evidence.Id);
                }
            }

            if (latestEvidenceId == null)
            {
                return "There is no registry hive imported yet. Please import a hive first.";
            }

            // 2. Extract search terms from the question
            var stopWords = new[] { "find", "search", "for", "what", "is", "where", "are", "the", "in", "show", "me", "all", "get", "registry", "keys", "values", "hive", "about", "a", "an", "of", "to" };
            var words = question.Split(new[] { ' ', '?', '.', ',', '!' }, StringSplitOptions.RemoveEmptyEntries);
            var searchTerms = words.Where(w => !stopWords.Contains(w.ToLowerInvariant())).ToList();

            if (searchTerms.Count == 0)
            {
                return "I couldn't identify specific keywords to search for. Please be more specific (e.g. 'find usb' or 'search run').";
            }

            string query = string.Join(" ", searchTerms);

            // 3. Search the registry
            var results = await _search.SearchAsync(latestEvidenceId.Value, query);

            if (results == null || results.Count == 0)
            {
                return $"I searched the latest hive for '{query}', but found no matching registry keys or values.";
            }

            // 4. Format the output
            var sb = new StringBuilder();
            sb.AppendLine($"Found {results.Count} results in the latest hive for **'{query}'**. Here are the top matches:");
            sb.AppendLine();
            
            var topResults = results.Take(10).ToList();
            foreach (var r in topResults)
            {
                sb.AppendLine($"- **Path**: `{r.Path}`");
                if (!string.IsNullOrEmpty(r.ValueName))
                {
                    sb.AppendLine($"  - **Value Name**: `{r.ValueName}` ({r.ValueType})");
                    sb.AppendLine($"  - **Data**: `{r.DataAsString}`");
                }
            }

            if (results.Count > 10)
            {
                sb.AppendLine();
                sb.AppendLine($"*...and {results.Count - 10} more results not shown.*");
            }

            return sb.ToString();
        }
    }
}
