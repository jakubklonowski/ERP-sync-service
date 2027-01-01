namespace ErpSync.Infrastructure;

public sealed class PermanentErrorException(string message) : Exception(message);