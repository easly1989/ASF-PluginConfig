using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace ASFPluginConfig;

// ASF-ui has no extension point for plugins, so the host adds one script tag to its index.html: www/menu.js adds the sidebar
// entry. IWebServiceProvider.OnConfiguringEndpoints runs after ASF's static files, which answer GET / on their own, so the
// middleware has to come in through an IStartupFilter, which wraps the whole pipeline
internal sealed class MenuEntryStartupFilter : IStartupFilter {
	internal const string ScriptTag = $"<script src=\"{ASFPluginConfig.PageWebPath}/menu.js\" defer></script>";

	private const string HeadEnd = "</head>";

	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app => {
		app.Use(Inject);
		next(app);
	};

	internal static string? WithScriptTag(string html) {
		int headEnd = html.IndexOf(HeadEnd, StringComparison.OrdinalIgnoreCase);

		return (headEnd < 0) || html.Contains(ScriptTag, StringComparison.Ordinal) ? null : html.Insert(headEnd, ScriptTag);
	}

	// The trimmed ASF has no Path.HasExtension, so the last segment is looked at by hand. A route with a dot in its last
	// segment counts as a file: loaded directly, it gets no script tag and so no sidebar entry, which is the cheap failure
	private static bool HasExtension(string? path) => path is not null && path.LastIndexOf('.', StringComparison.Ordinal) > path.LastIndexOf('/', StringComparison.Ordinal);

	internal static async Task Inject(HttpContext context, RequestDelegate next) {
		// Page loads only: ASF-ui's routes. Files (a path with an extension), the API and this plugin's page stay as ASF serves them
		if (!HttpMethods.IsGet(context.Request.Method) || HasExtension(context.Request.Path.Value) || context.Request.Path.StartsWithSegments("/Api", StringComparison.OrdinalIgnoreCase) || context.Request.Path.StartsWithSegments(ASFPluginConfig.PageWebPath, StringComparison.OrdinalIgnoreCase) || !context.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase)) {
			await next(context).ConfigureAwait(false);

			return;
		}

		// The body is read and rewritten here, so it must arrive whole, plain and never as a 304 for a copy cached without the tag
		context.Request.Headers.Remove(HeaderNames.AcceptEncoding);
		context.Request.Headers.Remove(HeaderNames.IfNoneMatch);
		context.Request.Headers.Remove(HeaderNames.IfModifiedSince);
		context.Request.Headers.Remove(HeaderNames.Range);

		Stream original = context.Response.Body;

		using MemoryStream buffer = new();

		context.Response.Body = buffer;

		try {
			await next(context).ConfigureAwait(false);
		} finally {
			context.Response.Body = original;
		}

		byte[] body = buffer.ToArray();

		if (context.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true && !context.Response.Headers.ContainsKey(HeaderNames.ContentEncoding) && (WithScriptTag(Encoding.UTF8.GetString(body)) is { } html)) {
			body = Encoding.UTF8.GetBytes(html);

			// A copy cached with the tag must not match the file served without it, should the option be turned off later
			if (context.Response.Headers.ETag.ToString() is { Length: > 0 } etag) {
				context.Response.Headers.ETag = $"W/\"{(etag.StartsWith("W/", StringComparison.Ordinal) ? etag[2..] : etag).Trim('"')}-plugin-config\"";
			}
		}

		context.Response.ContentLength = body.Length;

		await original.WriteAsync(body, context.RequestAborted).ConfigureAwait(false);
	}
}
