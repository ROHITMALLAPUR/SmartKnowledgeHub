
using SmartKnowledgeHub.API.DTOs;

namespace SmartKnowledgeHub.API.Middleware
{
    public class ExceptionHandlingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionHandlingMiddleware> _logger;

        public ExceptionHandlingMiddleware(
            RequestDelegate next,
            ILogger<ExceptionHandlingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (InvalidDataException ex)
            {
                _logger.LogWarning(ex, "Invalid uploaded document.");

                context.Response.StatusCode =
                    StatusCodes.Status400BadRequest;

                context.Response.ContentType = "application/json";

                var errorResponse = new ErrorResponseDto
                {
                    StatusCode = 400,
                    Message = ex.Message
                };

                await context.Response.WriteAsJsonAsync(errorResponse);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Validation error occurred.");

                context.Response.StatusCode =
                    StatusCodes.Status400BadRequest;

                context.Response.ContentType = "application/json";

                var errorResponse = new ErrorResponseDto
                {
                    StatusCode = 400,
                    Message = ex.Message
                };

                await context.Response.WriteAsJsonAsync(errorResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An unexpected error occurred.");

                context.Response.StatusCode =
                    StatusCodes.Status500InternalServerError;

                context.Response.ContentType = "application/json";

                var errorResponse = new ErrorResponseDto
                {
                    StatusCode = 500,
                    Message = "An unexpected error occurred."
                };

                await context.Response.WriteAsJsonAsync(errorResponse);
            }
        }
    }
}
