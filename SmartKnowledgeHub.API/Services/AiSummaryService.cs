
using System.Net.Http.Json;
using System.Text.Json.Serialization;


namespace SmartKnowledgeHub.API.Services
{
    public class AiSummaryService : IAiSummaryService
    {
        private readonly HttpClient _httpClient;

        public AiSummaryService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<string> GenerateSummaryAsync(string documentContent)
        {
            if (string.IsNullOrWhiteSpace(documentContent))
            {
                throw new ArgumentException(
                    "Document content cannot be empty.");
            }

            var request = new
            {
                model = "gemma3:4b",
                messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = $"""
                            Summarise the following document in clear,
                            meaningful bullet points.

                            Use only the information provided.
                            Do not invent facts or decisions.

                            Document:
                            {documentContent}
                            """
                    }
                },
                stream = false
            };

            using var response = await _httpClient.PostAsJsonAsync(
                "http://localhost:11434/api/chat",
                request);

            response.EnsureSuccessStatusCode();

            var result = await response.Content
                .ReadFromJsonAsync<OllamaChatResponse>();

            var summary = result?.Message?.Content;

            if (string.IsNullOrWhiteSpace(summary))
            {
                throw new InvalidOperationException(
                    "AI model returned an empty summary.");
            }

            return summary.Trim();
        }

        private class OllamaChatResponse
        {
            [JsonPropertyName("message")]
            public OllamaMessage? Message { get; set; }
        }

        private class OllamaMessage
        {
            [JsonPropertyName("content")]
            public string? Content { get; set; }
        }
    }
}
