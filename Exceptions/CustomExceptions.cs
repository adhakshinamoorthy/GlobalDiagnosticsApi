namespace GlobalDiagnosticsApi.Exceptions;

// Primary constructors keep simple domain exceptions concise in C# 14.
public sealed class DemoValidationException(string message) : Exception(message);

public sealed class DemoNotFoundException(string message) : Exception(message);

public sealed class DemoCrashException(string message) : Exception(message);
