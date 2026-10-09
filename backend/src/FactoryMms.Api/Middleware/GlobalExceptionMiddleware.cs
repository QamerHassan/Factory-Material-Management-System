using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Authentication;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Api.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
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
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault() 
            ?? context.TraceIdentifier;

        context.Response.ContentType = "application/json";
        context.Response.Headers["X-Correlation-Id"] = correlationId;

        var response = new ErrorResponse
        {
            TraceId = correlationId
        };
        var statusCode = HttpStatusCode.InternalServerError;

        switch (exception)
        {
            case FactoryMms.Application.Exceptions.GateVarianceException varEx:
                statusCode = HttpStatusCode.UnprocessableEntity;
                response.Code = "GATE_VARIANCE_EXCEEDED";
                response.Message = varEx.Result.Message;
                response.Details = varEx.Result;
                break;

            case InvalidCredentialException credEx:
                statusCode = HttpStatusCode.Unauthorized;
                response.Code = "UNAUTHORIZED";
                response.Message = credEx.Message;
                break;

            case UnauthorizedAccessException authEx:
                statusCode = HttpStatusCode.Forbidden;
                response.Code = "FORBIDDEN";
                response.Message = authEx.Message;
                break;

            case FactoryMms.Application.Exceptions.NotFoundException appNotFoundEx:
                statusCode = HttpStatusCode.NotFound;
                response.Code = "NOT_FOUND";
                response.Message = appNotFoundEx.Message;
                break;

            case FactoryMms.Application.Exceptions.TooManyRequestsException rateEx:
                statusCode = HttpStatusCode.TooManyRequests;
                response.Code = "TOO_MANY_REQUESTS";
                response.Message = rateEx.Message;
                break;

            case KeyNotFoundException notFoundEx:
                statusCode = HttpStatusCode.NotFound;
                response.Code = "NOT_FOUND";
                response.Message = notFoundEx.Message;
                break;

            case FactoryMms.Application.Exceptions.ConflictException conflictEx:
                statusCode = HttpStatusCode.Conflict;
                response.Code = "CONFLICT";
                response.Message = conflictEx.Message;
                break;

            case Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException:
                statusCode = HttpStatusCode.Conflict;
                response.Code = "CONFLICT";
                response.Message = "The record was modified or transitioned by another transaction. Please reload and try again.";
                break;

            case Microsoft.EntityFrameworkCore.DbUpdateException dbEx when dbEx.InnerException is Npgsql.PostgresException pgEx && pgEx.SqlState == "23505":
                statusCode = HttpStatusCode.Conflict;
                response.Code = "CONFLICT";
                response.Message = "The operation conflicted with another concurrent transaction. Please reload and try again.";
                break;

            case TimeoutException:
            case Npgsql.NpgsqlException npgEx when npgEx.IsTransient:
                _logger.LogWarning(exception, "Database timeout or transient connectivity failure: {Message}", exception.Message);
                statusCode = HttpStatusCode.ServiceUnavailable;
                response.Code = "SERVICE_UNAVAILABLE";
                response.Message = "The database service is temporarily busy or unavailable. Please retry your request shortly.";
                break;

            case FactoryMms.Application.Exceptions.ValidationException appValEx:
                statusCode = HttpStatusCode.BadRequest;
                response.Code = "VALIDATION_ERROR";
                response.Message = appValEx.Message;
                break;

            case ValidationException valEx:
                statusCode = HttpStatusCode.BadRequest;
                response.Code = "VALIDATION_ERROR";
                response.Message = "One or more validation errors occurred.";
                response.Details = valEx.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                break;

            case InvalidOperationException opEx:
                statusCode = HttpStatusCode.Conflict;
                response.Code = "CONFLICT";
                response.Message = opEx.Message;
                break;

            case ArgumentException argEx:
                statusCode = HttpStatusCode.BadRequest;
                response.Code = "BAD_REQUEST";
                response.Message = argEx.Message;
                break;

            default:
                _logger.LogError(exception, "An unhandled exception occurred: {Message}", exception.Message);
                statusCode = HttpStatusCode.InternalServerError;
                response.Code = "INTERNAL_SERVER_ERROR";
                response.Message = "An unexpected error occurred. Please try again later.";
                break;
        }

        context.Response.StatusCode = (int)statusCode;

        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(response, jsonOptions));
    }
}
