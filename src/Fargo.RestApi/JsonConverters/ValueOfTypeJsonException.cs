using Fargo.Core.Common;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// A value object the request body gives in a form its type does not accept. Each form has its own subclass and code.
/// </summary>
/// <param name="typeName">The name of the value object type, such as <c>Name</c>.</param>
public abstract class ValueOfTypeJsonException(string code, string message, string typeName, Exception? innerException = null)
    : FargoValueJsonException(code, message, innerException)
{
    public string TypeName { get; } = typeName;
}

/// <summary>A value object that is not a JSON string.</summary>
public sealed class ValueNotStringJsonException(string typeName)
    : ValueOfTypeJsonException(FargoErrorCodes.ValueNotString, $"{typeName} must be a string.", typeName);

/// <summary>A value object that is not a JSON integer.</summary>
public sealed class ValueNotIntegerJsonException(string typeName)
    : ValueOfTypeJsonException(FargoErrorCodes.ValueNotInteger, $"{typeName} must be an integer.", typeName);

/// <summary>A value object the domain rejects.</summary>
public sealed class ValueInvalidJsonException(string typeName, ArgumentException innerException)
    : ValueOfTypeJsonException(FargoErrorCodes.ValueInvalid, $"Invalid {typeName}: {innerException.Message}", typeName, innerException);
