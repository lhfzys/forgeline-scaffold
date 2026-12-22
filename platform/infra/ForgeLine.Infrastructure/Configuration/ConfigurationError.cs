namespace ForgeLine.Infrastructure.Configuration;

public sealed record ConfigurationError(
    string FilePath,
    string Code,
    string Message,
    string? JsonPath = null,
    long? LineNumber = null,
    long? BytePositionInLine = null);

public static class ConfigurationErrorCodes
{
    public const string InvalidJson = nameof(InvalidJson);
    public const string InvalidRootType = nameof(InvalidRootType);
    public const string RequiredPropertyMissing = nameof(RequiredPropertyMissing);
    public const string UnknownProperty = nameof(UnknownProperty);
    public const string DuplicateProperty = nameof(DuplicateProperty);
    public const string InvalidValue = nameof(InvalidValue);
    public const string UnsupportedSchemaVersion = nameof(UnsupportedSchemaVersion);
    public const string Utf8BomNotAllowed = nameof(Utf8BomNotAllowed);
    public const string ReadFailed = nameof(ReadFailed);
}
