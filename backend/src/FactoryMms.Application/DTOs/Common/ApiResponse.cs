using System.Collections.Generic;

namespace FactoryMms.Application.DTOs.Common;

public class ErrorResponse
{
    public string Code { get; set; } = "ERROR";
    public string Message { get; set; } = string.Empty;
    public object? Details { get; set; }
    public string? TraceId { get; set; }

    public ErrorResponse() { }

    public ErrorResponse(string code, string message, object? details = null, string? traceId = null)
    {
        Code = code;
        Message = message;
        Details = details;
        TraceId = traceId;
    }
}

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public T? Data { get; set; }
    public List<string>? Errors { get; set; }

    public static ApiResponse<T> Ok(T data, string? message = null)
    {
        return new ApiResponse<T> { Success = true, Data = data, Message = message };
    }

    public static ApiResponse<T> Fail(string message, List<string>? errors = null)
    {
        return new ApiResponse<T> { Success = false, Message = message, Errors = errors };
    }
}
