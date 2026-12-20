namespace PaperTrade.Api.Services
{
    /// <summary>
    /// A business-rule failure. With a Field it becomes a 400 validation problem keyed by that field, otherwise a
    /// problem with this status and title.
    /// </summary>
    public record ServiceError(int Status, string Title, string? Field = null)
    {
        public static ServiceError Validation(string field, string message) => new(StatusCodes.Status400BadRequest, message, field);
        public static ServiceError NotFound(string title) => new(StatusCodes.Status404NotFound, title);
        public static ServiceError Conflict(string title) => new(StatusCodes.Status409Conflict, title);
    }

    public record ServiceResult<T>(T? Value, ServiceError? Error)
    {
        public static implicit operator ServiceResult<T>(T value) => new(value, null);
        public static implicit operator ServiceResult<T>(ServiceError error) => new(default, error);
    }
}
