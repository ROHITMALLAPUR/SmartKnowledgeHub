using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing.Constraints;
using SmartKnowledgeHub.API.DTOs;
using SmartKnowledgeHub.API.Models;
using SmartKnowledgeHub.API.Services;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
namespace SmartKnowledgeHub.API.Controllers

{
    [Authorize]
    [ApiController]
    [Route("api/[Controller]")]
    public class DocumentController : ControllerBase
    {
        private readonly IDocumentService _documentService;

        public DocumentController(IDocumentService documentService)
        {
            _documentService = documentService;

        }


        [HttpPost("{id}/summary")]
        public async Task<IActionResult> GenerateSummary(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var document = await _documentService
                    .GenerateSummaryAsync(id, userId);

                return Ok(document);
            }
            catch (KeyNotFoundException)
            {
                return NotFound("Document not found.");
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }


        [HttpGet]
        public async Task<IActionResult> GetDocuments()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized();
            }

            var documents = await _documentService.GetDocumentsAsync(userId);


            return Ok(documents);
        }


        [HttpGet("{id}")]

        public async Task<IActionResult> GetDocumentById(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userId == null)
            {
                return Unauthorized();
            }

            var document = await _documentService.GetDocumentByIdAsync(id, userId);

            if (document == null)
            {
                return NotFound(id);
            }



            return Ok(document);

        }

        [AllowAnonymous]

        [HttpPost]
        public async Task<IActionResult> CreateDocument([FromForm] DocumentCreateDto dto)
        {
            //Console.WriteLine("POST METHOD EXECUTED");

            var userId = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            //Console.WriteLine($"User ID: {userId}");

            if (userId == null)
            {
                return Unauthorized();
            }



            var document = await _documentService.CreateDocumentAsync(dto, userId);

            return CreatedAtAction
                (nameof(GetDocumentById),
                new { id = document.Id },
                document);

        }

        [HttpPut("{id}")]

        public async Task<IActionResult> UpdateDocument(int id, [FromBody] DocumentUpdateDto dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized();
            }

            var document = await _documentService.UpdateDocumentAsync(id, dto, userId);


            if (document == null)
            {
                return NotFound();
            }

            return Ok(document);
        }


        [HttpDelete("{id}")]

        public async Task<IActionResult> DeleteDocument(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized();
            }

            var document = await _documentService.DeleteDocumentAsync(id, userId);

            if (!document)
            {
                return NotFound();
            }

            return NoContent();
        }

        [HttpGet("{id}/file")]
        public async Task<IActionResult> GetDocumentFile(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized();
            }

            var document = await _documentService.GetDocumentFileAsync(id, userId);

            if (document == null || string.IsNullOrWhiteSpace(document.FilePath))
            {
                return NotFound("Document or file not found.");
            }

            var filePath = Path.GetFullPath(
                Path.Combine(
                    Directory.GetCurrentDirectory(),
                    document.FilePath));

            var uploadsFolder = Path.GetFullPath(
                Path.Combine(Directory.GetCurrentDirectory(), "uploads"));

            // Ensure the resolved file stays inside the uploads folder.
            if (!filePath.StartsWith(
                    uploadsFolder + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest("Invalid file path.");
            }

            if (!System.IO.File.Exists(filePath))
            {
                return NotFound("Physical file not found.");
            }

            var contentType = Path.GetExtension(document.FileName).ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".txt" => "text/plain",
                _ => "application/octet-stream"
            };

            return PhysicalFile(
                filePath,
                contentType,
                enableRangeProcessing: true);
        }

    }
}