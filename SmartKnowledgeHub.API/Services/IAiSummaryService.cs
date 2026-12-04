namespace SmartKnowledgeHub.API.Services
{
    public interface IAiSummaryService
    {

        Task<string> GenerateSummaryAsync(string documentContent);
    }
}
