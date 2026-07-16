# Global Diagnostics API

A .NET 10 Web API that demonstrates a reusable, application-wide middleware for two common cross-cutting concerns:

- measuring how long every HTTP request takes;
- converting unhandled application exceptions into consistent HTTP error responses.

The goal is to keep controllers focused on business behavior. Controllers do not need repeated `try`/`catch` blocks just to log failures or decide how an error should be returned to an HTTP client.

## What was developed

| File | Responsibility |
| --- | --- |
| `Middleware/DiagnosticMiddleware.cs` | Measures each request, writes a completion log, catches exceptions, and returns RFC 7807-style `ProblemDetails` JSON. |
| `Exceptions/CustomExceptions.cs` | Defines concise application exception types using C# primary constructors. |
| `Controllers/DemoController.cs` | Provides safe demo endpoints for normal, slow, validation, missing-resource, and unexpected-error scenarios. |
| `Program.cs` | Registers the middleware early in the pipeline and configures console logging. |
| `GlobalDiagnosticsApi.http` | Ready-to-run HTTP requests for Visual Studio's HTTP Client Window. |

## How the middleware works

For every request, ASP.NET Core invokes the diagnostic middleware before it invokes authorization and the selected controller action:

```text
HTTP request
    |
    v
DiagnosticMiddleware starts a high-resolution timer
    |
    v
Authorization + controller action
    |                         |
    | success                 | exception
    v                         v
normal HTTP response      ProblemDetails JSON response
    \                         /
     v                       v
DiagnosticMiddleware logs method, path, status, and elapsed time
```

### Request timing

The middleware records the starting timestamp with `Stopwatch.GetTimestamp()` and calculates elapsed time with `Stopwatch.GetElapsedTime()`. This uses the platform's high-resolution timer and avoids creating a `Stopwatch` object for every request.

When logging the elapsed milliseconds, it formats the number into a stack-allocated `Span<char>` with `TryFormat`. Stack allocation keeps the short formatting buffer off the managed heap; only the final logging value is materialized for the logging API. A typical console entry looks like this:

```text
GET /api/demo/slow completed with 200 in 1002.41 ms
```

### Exception handling

If an exception reaches the middleware before a response has begun, it:

1. writes an error log with the exception and request details;
2. selects an HTTP status code based on the exception type;
3. returns `application/problem+json` with a trace identifier that can be correlated with server logs;
4. still logs the request completion time.

The exception mapping is deliberately centralized:

| Exception | HTTP status | Response title |
| --- | ---: | --- |
| `DemoValidationException` | 400 | `Validation failed` |
| `DemoNotFoundException` | 404 | `Resource not found` |
| Any other exception, including `DemoCrashException` | 500 | `An unexpected error occurred` |

In the `Development` environment, error details include the original exception message to make learning and debugging easier. Outside development, 500 responses hide the internal exception detail and instruct callers to use the returned `traceId` when contacting support.

> The middleware cannot replace an HTTP response that has already started. In that case it logs the exception, because changing headers or a status code at that point is no longer valid HTTP behavior.

## Demo API

All endpoints are under `/api/demo`.

| Request | Expected status | Purpose |
| --- | ---: | --- |
| `GET /api/demo/fast` | 200 | Confirms the normal request path. |
| `GET /api/demo/slow?delayMs=1000` | 200 | Delays asynchronously so the completion log visibly reports about one second. |
| `GET /api/demo/slow?delayMs=-1` | 400 | Demonstrates validation exception handling. Valid values are 0 through 10,000 ms. |
| `GET /api/demo/not-found` | 404 | Demonstrates a mapped missing-resource error. |
| `GET /api/demo/crash` | 500 | Demonstrates a previously unhandled server exception. |

## Prerequisites

- .NET 10 SDK
- Visual Studio 2026 (recommended for the HTTP Client Window) or any terminal/HTTP client

The project targets `net10.0`. Its C# primary-constructor exception syntax is supported by the C# version that ships with the .NET 10 SDK.

## Run the API

From the project folder:

```powershell
dotnet restore
dotnet run --launch-profile http
```

The included HTTP launch profile listens at `http://localhost:5034`. Leave the application running while sending requests.

## Verify with Visual Studio's HTTP Client Window

1. Open `GlobalDiagnosticsApi.http` in Visual Studio 2026.
2. Confirm its first line is `@GlobalDiagnosticsApi_HostAddress = http://localhost:5034`.
3. Start the project with the **http** profile, or run the command above.
4. Click **Send Request** above each request block in the `.http` file.
5. Inspect the HTTP Client Window response and the application's console output.

Use the following checklist:

| Request to send | What to verify |
| --- | --- |
| `fast` | A `200 OK` JSON response and a completion log with a small elapsed time. |
| `slow?delayMs=1000` | A `200 OK` response and a completion log close to 1,000 ms. |
| `slow?delayMs=-1` | A `400 Bad Request` response with `application/problem+json`, title `Validation failed`, and a `traceId`. |
| `not-found` | A `404 Not Found` problem response with title `Resource not found`. |
| `crash` | A `500 Internal Server Error` problem response with title `An unexpected error occurred` and a `traceId`. |

An error response has this general shape:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.6.1",
  "title": "An unexpected error occurred",
  "status": 500,
  "detail": "A simulated unhandled exception occurred.",
  "instance": "/api/demo/crash",
  "traceId": "..."
}
```

The exact `type` and `traceId` values are generated by ASP.NET Core and vary by request. In a non-development environment, the 500 `detail` is intentionally replaced with a safe support message.

## Verify from a terminal (optional)

With the API running:

```powershell
curl.exe -i http://localhost:5034/api/demo/fast
curl.exe -i "http://localhost:5034/api/demo/slow?delayMs=1000"
curl.exe -i "http://localhost:5034/api/demo/slow?delayMs=-1"
curl.exe -i http://localhost:5034/api/demo/not-found
curl.exe -i http://localhost:5034/api/demo/crash
```

## Build check

Run this before committing or handing off changes:

```powershell
dotnet build
```

The expected result is a successful build with no warnings or errors.
