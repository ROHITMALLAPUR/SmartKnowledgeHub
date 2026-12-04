using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.EntityFrameworkCore;
using SmartKnowledgeHub.API.Data;
using SmartKnowledgeHub.API.DTOs;
using SmartKnowledgeHub.API.Models;
using System.Net.Http.Headers;
using System.Text;
using UglyToad.PdfPig;


namespace SmartKnowledgeHub.API.Services
{
    public class DocumentService : IDocumentService
    {

        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;

        private readonly IAiSummaryService _aiSummaryService;
        public DocumentService(AppDbContext context, IWebHostEnvironment environment, IAiSummaryService aiSummaryService)
        {

            _context = context;
            _environment = environment;
            _aiSummaryService = aiSummaryService;

        }

        public async Task<DocumentResponseDto> GenerateSummaryAsync(int id,string userId)
        {
            var document = await _context.Documents
                .FirstOrDefaultAsync(d => d.Id == id && d.UserId==userId);

            if (document == null)
            {
                throw new KeyNotFoundException(
                    $"Document with ID {id} was not found.");
            }

            if (string.IsNullOrWhiteSpace(document.Content))
            {
                throw new InvalidOperationException(
                    "Document does not contain extracted text.");
            }

            var summary = await _aiSummaryService
                .GenerateSummaryAsync(document.Content);

            document.Summary = summary;
            document.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return new DocumentResponseDto
            {
                Id = document.Id,
                Title = document.Title,
                FileName = document.FileName,
                FilePath = document.FilePath,
                Summary = document.Summary,
                UploadedBy = document.UserId,
                CreatedAt = document.CreatedAt,
                UpdatedAt = document.UpdatedAt
            };
        }

        public async Task<List<DocumentResponseDto>> GetDocumentsAsync(string userId)
        {

            var documents = await _context.Documents.Where(d => d.UserId == userId).ToListAsync();

            var response = documents.Select(document => new DocumentResponseDto
            {
                Id = document.Id,
                Title = document.Title,
                FileName = document.FileName,
                FilePath = document.FilePath,
                Summary = document.Summary,
                UploadedBy = document.UserId,
                CreatedAt = document.CreatedAt,
                UpdatedAt = document.UpdatedAt
            }).ToList();

            return response;

        }


        public async Task<DocumentResponseDto?> GetDocumentByIdAsync(int id, string userId)
        {


            var document = await _context.Documents.FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);

            if (document == null)
            {
                return null;
            }


            var response = new DocumentResponseDto
            {

                Id = document.Id,
                Title = document.Title,
                FileName = document.FileName,
                FilePath = document.FilePath,
                CreatedAt = document.CreatedAt,
                UpdatedAt = document.UpdatedAt,
                UploadedBy = document.UserId,
                Summary = document.Summary
            };

            return response;

        }

        private string ExtractDocsText(String filePath)
        {
            using var wordDocument = WordprocessingDocument.Open(filePath, false);

            var body = wordDocument.MainDocumentPart?.Document?.Body;

            if (body == null)
            {
                return string.Empty;
            }


            var paragraphs = body.Descendants<DocumentFormat.OpenXml.Wordprocessing.Paragraph>()
                            .Select(p => p.InnerText);

            return string.Join(Environment.NewLine, paragraphs);

        }

        private string ExtractPdfText(string filePath)
        {
            var extractedText = new StringBuilder();

            using (var pdfDocument = PdfDocument.Open(filePath))
            {
                foreach (var page in pdfDocument.GetPages())
                {
                    extractedText.AppendLine(page.Text);
                }
            }

            return extractedText.ToString();
        }

        private void DeleteUploadedFile(string filePath)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }

        public async Task<DocumentResponseDto> CreateDocumentAsync(DocumentCreateDto dto, string userId)
        {
            if (dto.File == null || dto.File.Length == 0)
            {
                throw new ArgumentException("File is required.");
            }

            const long maxFileSize = 10 * 1024 * 1024; // 10 MB

            if (dto.File.Length > maxFileSize)
            {
                throw new ArgumentException("File size exceeds the maximum limit of 10 MB.");
            }

            var allowedExtensions = new[] { ".pdf", ".docx", ".txt" };

            var extention = Path.GetExtension(dto.File.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(extention))
            {
                throw new ArgumentException("Invalid file type. Only PDF, DOCX, and TXT files are allowed.");
            }

            var uploadsFolder = Path.Combine(_environment.ContentRootPath, "uploads");

            Directory.CreateDirectory(uploadsFolder);

            var extension = Path.GetExtension(dto.File.FileName);

            var storedFileName = $"{Guid.NewGuid()}{extension}";

            var physicalFilePath = Path.Combine(uploadsFolder, storedFileName);

            using (var stream = new FileStream(physicalFilePath, FileMode.Create))
            {
                await dto.File.CopyToAsync(stream);
            }
            string? extractedContent = null;

            try
            {

                if (extention == ".txt")
                {
                    extractedContent = await File.ReadAllTextAsync(physicalFilePath);
                }
                else if (extention == ".docx")
                {
                    extractedContent = ExtractDocsText(physicalFilePath);
                }
                else if (extention == ".pdf")
                {
                    extractedContent = ExtractPdfText(physicalFilePath);
                }

            }

            catch (Exception)
            {
                DeleteUploadedFile(physicalFilePath);

                throw new InvalidDataException(
                    "Unable to extract text from the uploaded file. Please upload a valid document.");
            }


            var document = new Document
            {
                FileName = dto.File.FileName,
                FilePath = Path.Combine("uploads", storedFileName),
                Title = dto.Title,
                Content = extractedContent,
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                _context.Documents.Add(document);

                await _context.SaveChangesAsync();
            }
            catch (Exception)
            {
                // Remove the uploaded physical file
                DeleteUploadedFile(physicalFilePath);

                throw;
            }

            var response = new DocumentResponseDto
            {
                Id = document.Id,
                Title = document.Title,
                FileName = document.FileName,
                FilePath = document.FilePath,
                Summary = document.Summary,
                UploadedBy = document.UserId,
                CreatedAt = document.CreatedAt,
                UpdatedAt = document.UpdatedAt
            };

            return response;
        }


        public async Task<DocumentResponseDto?> UpdateDocumentAsync(int id, DocumentUpdateDto dto, string userId)
        {


            var document = await _context.Documents.FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);

            if (document == null)
            {
                return null;

            }

            document.Title = dto.Title;
            document.UpdatedAt = DateTime.UtcNow;



            await _context.SaveChangesAsync();



            var response = new DocumentResponseDto
            {
                Id = document.Id,
                Title = document.Title,
                FileName = document.FileName,
                FilePath = document.FilePath,
                Summary = document.Summary,
                UploadedBy = document.UserId,
                CreatedAt = document.CreatedAt,
                UpdatedAt = document.UpdatedAt
            };

            return response;

        }

        public async Task<bool> DeleteDocumentAsync(int id, string userId)
        {
            var document = await _context.Documents
                .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);

            if (document == null)
            {
                return false;
            }

            // Delete the physical file only if a file path exists
            if (!string.IsNullOrEmpty(document.FilePath))
            {
                var filePath = Path.Combine(
                    _environment.ContentRootPath,
                    document.FilePath);

                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }

            // Delete the database record
            _context.Documents.Remove(document);

            await _context.SaveChangesAsync();

            return true;
        }

        public async Task<Document?> GetDocumentFileAsync(int id, string userId)
        {
            return await _context.Documents
                .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);
        }


    }


}
