
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Moq;
using SmartKnowledgeHub.API.Data;
using SmartKnowledgeHub.API.Models;
using SmartKnowledgeHub.API.Services;
using Xunit;
using Microsoft.AspNetCore.Http;
using System.Text;
using System.IO;
using SmartKnowledgeHub.API.DTOs;

namespace SmartKnowledgeHub.Tests
{
    public class DocumentServiceTests
    {
        [Fact]
        public async Task GetDocumentsAsync_ShouldReturnOnlyDocumentsBelongingToUser()
        {
            // ARRANGE

            // Create a separate in-memory database for this test.
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new AppDbContext(options);

            // Create fake dependencies.
            var mockEnvironment = new Mock<IWebHostEnvironment>();
            var mockAiSummaryService = new Mock<IAiSummaryService>();

            // Create the service we want to test.
            var documentService = new DocumentService(
                context,
                mockEnvironment.Object,
                mockAiSummaryService.Object
            );

            // Insert test documents belonging to two users.
            context.Documents.AddRange(
                new Document
                {
                    Id = 1,
                    Title = "User A Document 1",
                    FileName = "document1.txt",
                    UserId = "UserA",
                    CreatedAt = DateTime.UtcNow
                },
                new Document
                {
                    Id = 2,
                    Title = "User A Document 2",
                    FileName = "document2.pdf",
                    UserId = "UserA",
                    CreatedAt = DateTime.UtcNow
                },
                new Document
                {
                    Id = 3,
                    Title = "User B Document",
                    FileName = "document3.docx",
                    UserId = "UserB",
                    CreatedAt = DateTime.UtcNow
                }
            );

            await context.SaveChangesAsync();

            // ACT

            // Request documents belonging to User A.
            var result = await documentService.GetDocumentsAsync("UserA");

            // ASSERT

            // User A should receive exactly two documents.
            Assert.Equal(2, result.Count);

            // Every returned document must belong to User A.
            Assert.All(result, document =>
                Assert.Equal("UserA", document.UploadedBy));

            // User B's document must not be included.
            Assert.DoesNotContain(result, document =>
                document.Title == "User B Document");
        }


        [Fact]
        public async Task GetDocumentByIdAsync_ShouldReturnDocument_WhenUserOwnsIt()
        {
            // ARRANGE
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new AppDbContext(options);

            var mockEnvironment = new Mock<IWebHostEnvironment>();
            var mockAiSummaryService = new Mock<IAiSummaryService>();

            var service = new DocumentService(
                context,
                mockEnvironment.Object,
                mockAiSummaryService.Object);

            context.Documents.Add(new Document
            {
                Id = 1,
                Title = "User A Document",
                FileName = "test.txt",
                UserId = "UserA",
                CreatedAt = DateTime.UtcNow
            });

            await context.SaveChangesAsync();

            // ACT
            var result = await service.GetDocumentByIdAsync(1, "UserA");

            // ASSERT
            Assert.NotNull(result);
            Assert.Equal("User A Document", result.Title);
            Assert.Equal("UserA", result.UploadedBy);
        }

        [Fact]
        public async Task GetDocumentByIdAsync_ShouldReturnNull_WhenDocumentBelongsToAnotherUser()
        {
            // ARRANGE
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new AppDbContext(options);

            var mockEnvironment = new Mock<IWebHostEnvironment>();
            var mockAiSummaryService = new Mock<IAiSummaryService>();

            var service = new DocumentService(
                context,
                mockEnvironment.Object,
                mockAiSummaryService.Object);

            context.Documents.Add(new Document
            {
                Id = 1,
                Title = "User A Document",
                FileName = "test.txt",
                UserId = "UserA",
                CreatedAt = DateTime.UtcNow
            });

            await context.SaveChangesAsync();

            // ACT
            var result = await service.GetDocumentByIdAsync(1, "UserB");

            // ASSERT
            Assert.Null(result);
        }



        [Fact]
        public async Task CreateDocumentAsync_ShouldRejectEmptyFile()
        {
            var service = CreateUploadTestService(out var context, out _);

            using var stream = new MemoryStream();

            var file = new FormFile(stream, 0, 0, "File", "empty.txt");

            var dto = new DocumentCreateDto
            {
                Title = "Empty Document",
                File = file
            };

            await Assert.ThrowsAsync<ArgumentException>(
                () => service.CreateDocumentAsync(dto, "UserA"));
        }


        [Fact]
        public async Task CreateDocumentAsync_ShouldRejectUnsupportedFileType()
        {
            var service = CreateUploadTestService(out var context, out _);

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Test content"));

            var file = new FormFile(stream, 0, stream.Length, "File", "test.exe");

            var dto = new DocumentCreateDto
            {
                Title = "Invalid Document",
                File = file
            };

            await Assert.ThrowsAsync<ArgumentException>(
                () => service.CreateDocumentAsync(dto, "UserA"));
        }


        [Fact]
        public async Task CreateDocumentAsync_ShouldRejectFileLargerThan10MB()
        {
            var service = CreateUploadTestService(out var context, out _);

            byte[] fileContent = new byte[10 * 1024 * 1024 + 1];

            using var stream = new MemoryStream(fileContent);

            var file = new FormFile(stream, 0, stream.Length, "File", "large.txt");

            var dto = new DocumentCreateDto
            {
                Title = "Large Document",
                File = file
            };

            await Assert.ThrowsAsync<ArgumentException>(
                () => service.CreateDocumentAsync(dto, "UserA"));
        }


        [Fact]
        public async Task CreateDocumentAsync_ShouldUploadValidTxtFile()
        {
            var service = CreateUploadTestService(out var context, out var tempPath);

            try
            {
                string expectedContent = "This is a Smart Knowledge Hub test document.";

                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(expectedContent));

                var file = new FormFile(stream, 0, stream.Length, "File", "notes.txt");

                var dto = new DocumentCreateDto
                {
                    Title = "Test Document",
                    File = file
                };

                var result = await service.CreateDocumentAsync(dto, "UserA");

                var savedDocument = await context.Documents.FindAsync(result.Id);

                Assert.NotNull(savedDocument);
                Assert.Equal("Test Document", result.Title);
                Assert.Equal("notes.txt", result.FileName);
                Assert.Equal("UserA", savedDocument.UserId);
                Assert.Equal(expectedContent, savedDocument.Content);
                Assert.False(string.IsNullOrWhiteSpace(savedDocument.FilePath));

                Assert.True(
                    File.Exists(Path.Combine(tempPath, savedDocument.FilePath!)));
            }
            finally
            {
                if (Directory.Exists(tempPath))
                {
                    Directory.Delete(tempPath, true);
                }
            }
        }

        private DocumentService CreateUploadTestService(
    out AppDbContext context,
    out string tempPath)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            context = new AppDbContext(options);

            tempPath = Path.Combine(
                Path.GetTempPath(),
                Guid.NewGuid().ToString());

            var environment = new Mock<IWebHostEnvironment>();

            environment.Setup(e => e.ContentRootPath)
                .Returns(tempPath);

            var aiSummaryService = new Mock<IAiSummaryService>();

            return new DocumentService(
                context,
                environment.Object,
                aiSummaryService.Object);
        }

        [Fact]
        public async Task UpdateDocumentAsync_ShouldUpdateTitle_WhenUserOwnsDocument()
        {
            var service = CreateUploadTestService(out var context, out _);

            var document = new Document
            {
                Title = "Old Title",
                FileName = "notes.txt",
                FilePath = "uploads/notes.txt",
                UserId = "UserA",
                Content = "Test content",
                CreatedAt = DateTime.UtcNow
            };

            context.Documents.Add(document);
            await context.SaveChangesAsync();

            var dto = new DocumentUpdateDto
            {
                Title = "Updated Title"
            };

            var result = await service.UpdateDocumentAsync(
                document.Id, dto, "UserA");

            Assert.NotNull(result);
            Assert.Equal("Updated Title", result.Title);
            Assert.Equal("UserA", result.UploadedBy);
            Assert.NotNull(result.UpdatedAt);

            var updatedDocument = await context.Documents.FindAsync(document.Id);

            Assert.Equal("Updated Title", updatedDocument!.Title);
        }


        [Fact]
        public async Task UpdateDocumentAsync_ShouldReturnNull_WhenDocumentBelongsToAnotherUser()
        {
            var service = CreateUploadTestService(out var context, out _);

            var document = new Document
            {
                Title = "Original Title",
                FileName = "notes.txt",
                UserId = "UserA",
                CreatedAt = DateTime.UtcNow
            };

            context.Documents.Add(document);
            await context.SaveChangesAsync();

            var dto = new DocumentUpdateDto
            {
                Title = "Changed By UserB"
            };

            var result = await service.UpdateDocumentAsync(
                document.Id, dto, "UserB");

            Assert.Null(result);

            var savedDocument = await context.Documents.FindAsync(document.Id);

            Assert.Equal("Original Title", savedDocument!.Title);
        }


        [Fact]
        public async Task DeleteDocumentAsync_ShouldDeleteDocumentAndPhysicalFile_WhenUserOwnsDocument()
        {
            var service = CreateUploadTestService(out var context, out var tempPath);

            try
            {
                var uploadsFolder = Path.Combine(tempPath, "uploads");

                Directory.CreateDirectory(uploadsFolder);

                var physicalFilePath = Path.Combine(uploadsFolder, "notes.txt");

                await File.WriteAllTextAsync(physicalFilePath, "Test content");

                var document = new Document
                {
                    Title = "Test Document",
                    FileName = "notes.txt",
                    FilePath = Path.Combine("uploads", "notes.txt"),
                    UserId = "UserA",
                    Content = "Test content",
                    CreatedAt = DateTime.UtcNow
                };

                context.Documents.Add(document);
                await context.SaveChangesAsync();

                var result = await service.DeleteDocumentAsync(
                    document.Id, "UserA");

                Assert.True(result);

                var deletedDocument = await context.Documents.FindAsync(document.Id);

                Assert.Null(deletedDocument);
                Assert.False(File.Exists(physicalFilePath));
            }
            finally
            {
                if (Directory.Exists(tempPath))
                {
                    Directory.Delete(tempPath, true);
                }
            }
        }


        [Fact]
        public async Task DeleteDocumentAsync_ShouldNotDeleteDocument_WhenDocumentBelongsToAnotherUser()
        {
            var service = CreateUploadTestService(out var context, out var tempPath);

            try
            {
                var uploadsFolder = Path.Combine(tempPath, "uploads");

                Directory.CreateDirectory(uploadsFolder);

                var physicalFilePath = Path.Combine(uploadsFolder, "notes.txt");

                await File.WriteAllTextAsync(physicalFilePath, "Test content");

                var document = new Document
                {
                    Title = "UserA Document",
                    FileName = "notes.txt",
                    FilePath = Path.Combine("uploads", "notes.txt"),
                    UserId = "UserA",
                    Content = "Test content",
                    CreatedAt = DateTime.UtcNow
                };

                context.Documents.Add(document);
                await context.SaveChangesAsync();

                var result = await service.DeleteDocumentAsync(
                    document.Id, "UserB");

                Assert.False(result);

                var savedDocument = await context.Documents.FindAsync(document.Id);

                Assert.NotNull(savedDocument);
                Assert.Equal("UserA", savedDocument.UserId);
                Assert.True(File.Exists(physicalFilePath));
            }
            finally
            {
                if (Directory.Exists(tempPath))
                {
                    Directory.Delete(tempPath, true);
                }
            }
        }
        private DocumentService CreateSummaryTestService(
    out AppDbContext context,
    out Mock<IAiSummaryService> aiSummaryMock)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            context = new AppDbContext(options);

            var environment = new Mock<IWebHostEnvironment>();

            aiSummaryMock = new Mock<IAiSummaryService>();

            return new DocumentService(
                context,
                environment.Object,
                aiSummaryMock.Object);
        }

        [Fact]
        public async Task GenerateSummaryAsync_ShouldGenerateSummary_WhenUserOwnsDocument()
        {
            var service = CreateSummaryTestService(
                out var context, out var aiSummaryMock);

            var document = new Document
            {
                Title = "Test Document",
                FileName = "notes.txt",
                UserId = "UserA",
                Content = "This document explains software development.",
                CreatedAt = DateTime.UtcNow
            };

            context.Documents.Add(document);
            await context.SaveChangesAsync();

            aiSummaryMock
                .Setup(x => x.GenerateSummaryAsync(document.Content))
                .ReturnsAsync("This is the generated summary.");

            var result = await service.GenerateSummaryAsync(
                document.Id, "UserA");

            Assert.NotNull(result);
            Assert.Equal("This is the generated summary.", result.Summary);
            Assert.Equal("UserA", result.UploadedBy);

            aiSummaryMock.Verify(
                x => x.GenerateSummaryAsync(document.Content),
                Times.Once);
        }


        [Fact]
        public async Task GenerateSummaryAsync_ShouldSaveSummaryInDatabase()
        {
            var service = CreateSummaryTestService(
                out var context, out var aiSummaryMock);

            var document = new Document
            {
                Title = "Test Document",
                FileName = "notes.txt",
                UserId = "UserA",
                Content = "Original document content.",
                CreatedAt = DateTime.UtcNow
            };

            context.Documents.Add(document);
            await context.SaveChangesAsync();

            aiSummaryMock
                .Setup(x => x.GenerateSummaryAsync(document.Content))
                .ReturnsAsync("Saved summary.");

            await service.GenerateSummaryAsync(document.Id, "UserA");

            var savedDocument = await context.Documents.FindAsync(document.Id);

            Assert.Equal("Saved summary.", savedDocument!.Summary);
            Assert.NotNull(savedDocument.UpdatedAt);
        }


        [Fact]
        public async Task GenerateSummaryAsync_ShouldThrowKeyNotFoundException_WhenDocumentBelongsToAnotherUser()
        {
            var service = CreateSummaryTestService(
                out var context, out var aiSummaryMock);

            var document = new Document
            {
                Title = "UserA Document",
                FileName = "notes.txt",
                UserId = "UserA",
                Content = "Document content.",
                CreatedAt = DateTime.UtcNow
            };

            context.Documents.Add(document);
            await context.SaveChangesAsync();

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => service.GenerateSummaryAsync(document.Id, "UserB"));

            aiSummaryMock.Verify(
                x => x.GenerateSummaryAsync(It.IsAny<string>()),
                Times.Never);
        }


        [Fact]
        public async Task GenerateSummaryAsync_ShouldThrowInvalidOperationException_WhenDocumentContentIsEmpty()
        {
            var service = CreateSummaryTestService(
                out var context, out var aiSummaryMock);

            var document = new Document
            {
                Title = "Empty Document",
                FileName = "empty.txt",
                UserId = "UserA",
                Content = "",
                CreatedAt = DateTime.UtcNow
            };

            context.Documents.Add(document);
            await context.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.GenerateSummaryAsync(document.Id, "UserA"));

            aiSummaryMock.Verify(
                x => x.GenerateSummaryAsync(It.IsAny<string>()),
                Times.Never);
        }
        [Fact]
        public async Task GetDocumentFileAsync_ShouldReturnDocument_WhenUserOwnsIt()
        {
            var service = CreateUploadTestService(out var context, out _);

            var document = new Document
            {
                Title = "UserA Document",
                FileName = "notes.txt",
                FilePath = "uploads/notes.txt",
                UserId = "UserA",
                Content = "Test content",
                CreatedAt = DateTime.UtcNow
            };

            context.Documents.Add(document);
            await context.SaveChangesAsync();

            var result = await service.GetDocumentFileAsync(
                document.Id, "UserA");

            Assert.NotNull(result);
            Assert.Equal(document.Id, result.Id);
            Assert.Equal("UserA", result.UserId);
        }


        [Fact]
        public async Task GetDocumentFileAsync_ShouldReturnNull_WhenDocumentBelongsToAnotherUser()
        {
            var service = CreateUploadTestService(out var context, out _);

            var document = new Document
            {
                Title = "UserA Document",
                FileName = "notes.txt",
                UserId = "UserA",
                CreatedAt = DateTime.UtcNow
            };

            context.Documents.Add(document);
            await context.SaveChangesAsync();

            var result = await service.GetDocumentFileAsync(
                document.Id, "UserB");

            Assert.Null(result);
        }
        [Fact]
        public async Task CreateDocumentAsync_ShouldDeletePhysicalFile_WhenTextExtractionFails()
        {
            var service = CreateUploadTestService(
                out var context, out var tempPath);

            try
            {
                // Create invalid DOCX content.
                using var stream = new MemoryStream(
                    Encoding.UTF8.GetBytes("This is not a valid DOCX file."));

                var file = new FormFile(
                    stream, 0, stream.Length, "File", "corrupted.docx");

                var dto = new DocumentCreateDto
                {
                    Title = "Corrupted Document",
                    File = file
                };

                await Assert.ThrowsAsync<InvalidDataException>(
                    () => service.CreateDocumentAsync(dto, "UserA"));

                // Check whether the uploaded physical file was removed.
                var uploadsFolder = Path.Combine(tempPath, "uploads");

                Assert.True(Directory.Exists(uploadsFolder));
                Assert.Empty(Directory.GetFiles(uploadsFolder));

                // Check that no database record was created.
                Assert.Empty(await context.Documents.ToListAsync());
            }
            finally
            {
                if (Directory.Exists(tempPath))
                {
                    Directory.Delete(tempPath, true);
                }
            }
        }
    }
}
