namespace Eelarveanaluutik.Api.Services;

public sealed class RecordNotFoundException() : Exception("The requested record was not found.");

public sealed class CategoryInUseException() : Exception("This category is used by transactions or category rules.");
