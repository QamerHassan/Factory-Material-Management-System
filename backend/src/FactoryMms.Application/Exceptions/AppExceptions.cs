using System;

namespace FactoryMms.Application.Exceptions;

public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
    public ConflictException(string message, Exception innerException) : base(message, innerException) { }
}

public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
    public NotFoundException(string entityName, object key) 
        : base($"{entityName} with key '{key}' was not found.") { }
}

public class TooManyRequestsException : Exception
{
    public TooManyRequestsException(string message) : base(message) { }
}

public class GateVarianceException : Exception
{
    public FactoryMms.Application.DTOs.Requests.GateVarianceResultDto Result { get; }

    public GateVarianceException(FactoryMms.Application.DTOs.Requests.GateVarianceResultDto result) 
        : base(result.Message)
    {
        Result = result;
    }
}

public class ValidationException : Exception
{
    public ValidationException(string message) : base(message) { }
}
