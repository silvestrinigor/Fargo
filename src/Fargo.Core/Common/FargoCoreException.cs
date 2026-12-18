namespace Fargo.Core.Common;

public class FargoCoreException : Exception
{
    private const string defaultExceptionMessage = "Fargo core exception.";

    public FargoErrorType ErrorType { get; init; } = FargoErrorType.None;

    /// <summary>
    /// The <see cref="FargoErrorCodes"/> code clients word the error by. <see langword="null"/> reports the
    /// generic code of <see cref="ErrorType"/>.
    /// </summary>
    public string? Code { get; init; }


    public FargoCoreException() : base(defaultExceptionMessage) { }

    public FargoCoreException(string? message) : base(message) { }

    public FargoCoreException(string? message, Exception innerException)
        : base(message, innerException) { }

    public FargoCoreException(string? message, FargoErrorType errorType)
        : base(message)
    {
        ErrorType = errorType;
    }

    public FargoCoreException(string? message, FargoErrorType errorType, Exception innerException)
        : base(message, innerException)
    {
        ErrorType = errorType;
    }

    public FargoCoreException(FargoErrorType errorType, Exception innerException)
        : base(defaultExceptionMessage, innerException)
    {
        ErrorType = errorType;
    }

    /// <summary>
    /// An error with a specific code. The English <paramref name="message"/> stays the <c>detail</c> of the response.
    /// An error that reports values with its code is a subclass with those values as properties, which the exception
    /// handler of the API writes as the parameters of the response.
    /// </summary>
    public FargoCoreException(string code, string? message, FargoErrorType errorType)
        : base(message)
    {
        Code = code;
        ErrorType = errorType;
    }
}
