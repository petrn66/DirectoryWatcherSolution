using System.IO.Abstractions;
using DirectoryWatcher.Models;

namespace DirectoryWatcher.Infrastructure.Filters;

/// <summary>
/// Filtr pro validaci argumentu typu ScanRequest, který očekává cestu k adresáři.
/// </summary>
internal static class DirectoryValidationFilter
{
	public static Func<EndpointFilterInvocationContext, EndpointFilterDelegate, ValueTask<object?>> Validate(bool requireExistingDirectory)
	{
		return async (context, next) =>
		{
			var fileSystem = context.HttpContext.RequestServices.GetRequiredService<IFileSystem>();

			var requestIndex = FindScanRequestArgumentIndex(context);
			if (requestIndex is null)
			{
				return TypedResults.Problem(
					detail: "Endpoint neobsahuje požadovaný argument ScanRequest.",
					statusCode: StatusCodes.Status500InternalServerError);
			}

			var request = context.GetArgument<ScanRequest>(requestIndex.Value);

			if (string.IsNullOrWhiteSpace(request.DirectoryPath))
			{
				return TypedResults.ValidationProblem(new Dictionary<string, string[]>
				{
					[nameof(ScanRequest.DirectoryPath)] = ["Cesta k adresáři je povinná."]
				});
			}

			string normalizedPath;
			try
			{
				normalizedPath = fileSystem.Path.GetFullPath(request.DirectoryPath.Trim());
			}
			catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
			{
				return TypedResults.ValidationProblem(new Dictionary<string, string[]>
				{
					[nameof(ScanRequest.DirectoryPath)] = ["Cesta k adresáři není platná."]
				});
			}

			if (requireExistingDirectory && !fileSystem.Directory.Exists(normalizedPath))
			{
				return TypedResults.Problem(
					detail: $"Adresář '{normalizedPath}' neexistuje nebo není přístupný.",
					statusCode: StatusCodes.Status422UnprocessableEntity);
			}

			context.Arguments[requestIndex.Value] = request with { DirectoryPath = normalizedPath };

			return await next(context);
		};
	}

	private static int? FindScanRequestArgumentIndex(EndpointFilterInvocationContext context)
	{
		for (var i = 0; i < context.Arguments.Count; i++)
		{
			if (context.Arguments[i] is ScanRequest)
			{
				return i;
			}
		}

		return null;
	}
}
