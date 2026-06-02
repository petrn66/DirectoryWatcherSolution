using DirectoryWatcher.Infrastructure.Logging;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace DirectoryWatcher.Infrastructure.ExceptionHandling;

/// <summary>
/// Třída pro globální zpracování neodchycených výjimek v ASP.NET Core aplikaci.
/// </summary>
/// <param name="logger">Logger pro zaznamenávání výjimek.</param>
/// <param name="environment">Prostředí hostitele aplikace.</param>
internal sealed class GlobalExceptionHandler(
	ILogger<GlobalExceptionHandler> logger,
	IHostEnvironment environment)
	: IExceptionHandler
{
	public async ValueTask<bool> TryHandleAsync(
		HttpContext httpContext,
		Exception exception,
		CancellationToken cancellationToken = default)
	{
		logger.LogUnhandledException(exception, httpContext.TraceIdentifier);
		var problem = new ProblemDetails
		{
			Title = "Server error",
			Status = StatusCodes.Status500InternalServerError,
			Detail = environment.IsDevelopment()
				? exception.ToString()
				: null,
			Instance = httpContext.Request.Path
		};

		problem.Extensions.Add("traceId", httpContext.TraceIdentifier);

		httpContext.Response.StatusCode = problem.Status.Value;
		httpContext.Response.ContentType = "application/problem+json";

		await httpContext.Response.WriteAsJsonAsync(
			problem,
			cancellationToken);

		return true;
	}
}
