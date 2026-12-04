using SmartKnowledgeHub.API.DTOs;
using SmartKnowledgeHub.API.Models;


namespace SmartKnowledgeHub.API.Services

{
    public interface IDocumentService
    {
        Task<List<DocumentResponseDto>> GetDocumentsAsync(string userId);

        Task<DocumentResponseDto?> GetDocumentByIdAsync(int id, string userId);

        Task<DocumentResponseDto> CreateDocumentAsync(DocumentCreateDto dto, string userId);

        Task<DocumentResponseDto?> UpdateDocumentAsync(
            int id,
            DocumentUpdateDto dto,
            string userId);

        Task<bool> DeleteDocumentAsync(int id, string userId);

        Task<Document?> GetDocumentFileAsync(int id, string userId);

        Task<DocumentResponseDto> GenerateSummaryAsync(int id,string userId);

    }
}
