using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ASFPluginConfig.Tests;

#pragma warning disable CA1812 // MSTest uses this class during runtime
[TestClass]
internal sealed class MenuEntryTests {
	private const string Index = "<html><head><title>ASF</title></head><body></body></html>";

	[TestMethod]
	internal async Task APageLoadGetsTheTagAndAMatchingLength() {
		(DefaultHttpContext context, MemoryStream output) = Request("/bots", "text/html,application/xhtml+xml");

		await MenuEntryStartupFilter.Inject(context, WriteIndex).ConfigureAwait(false);

		string body = Encoding.UTF8.GetString(output.ToArray());

		Assert.Contains(MenuEntryStartupFilter.ScriptTag, body);
		Assert.AreEqual(output.Length, context.Response.ContentLength);
		Assert.AreEqual("W/\"abc-plugin-config\"", context.Response.Headers.ETag.ToString());
		Assert.IsFalse(context.Request.Headers.ContainsKey(HeaderNames.AcceptEncoding), "the body must reach the filter plain");
	}

	[TestMethod]
	internal async Task AWeakETagStaysOneWeakETag() {
		(DefaultHttpContext context, MemoryStream _) = Request("/", "text/html");

		await MenuEntryStartupFilter.Inject(context, async http => {
			await WriteIndex(http).ConfigureAwait(false);
			http.Response.Headers.ETag = "W/\"abc\"";
		}).ConfigureAwait(false);

		Assert.AreEqual("W/\"abc-plugin-config\"", context.Response.Headers.ETag.ToString());
	}

	[TestMethod]
	[DataRow("/Api/ASF", "text/html")]
	[DataRow("/plugin-config/", "text/html")]
	[DataRow("/assets/index.js", "text/html")]
	[DataRow("/bots", "application/json")]
	internal async Task EverythingElseIsServedAsASFServesIt(string path, string accept) {
		(DefaultHttpContext context, MemoryStream output) = Request(path, accept);

		await MenuEntryStartupFilter.Inject(context, WriteIndex).ConfigureAwait(false);

		Assert.AreEqual(Index, Encoding.UTF8.GetString(output.ToArray()));
		Assert.IsNull(context.Response.ContentLength);
	}

	[TestMethod]
	internal async Task ABodyThatIsNotHtmlPassesThroughWhole() {
		(DefaultHttpContext context, MemoryStream output) = Request("/bots", "text/html");

		await MenuEntryStartupFilter.Inject(context, async http => {
			http.Response.ContentType = "application/json";
			await http.Response.WriteAsync("{}").ConfigureAwait(false);
		}).ConfigureAwait(false);

		Assert.AreEqual("{}", Encoding.UTF8.GetString(output.ToArray()));
		Assert.AreEqual(2, context.Response.ContentLength);
	}

	private static (DefaultHttpContext Context, MemoryStream Output) Request(string path, string accept) {
		MemoryStream output = new();

		DefaultHttpContext context = new() {
			Response = { Body = output }
		};

		context.Request.Method = HttpMethods.Get;
		context.Request.Path = path;
		context.Request.Headers.Accept = accept;
		context.Request.Headers.AcceptEncoding = "gzip";

		return (context, output);
	}

	private static async Task WriteIndex(HttpContext context) {
		context.Response.ContentType = "text/html";
		context.Response.Headers.ETag = "\"abc\"";

		await context.Response.WriteAsync(Index).ConfigureAwait(false);
	}
}
#pragma warning restore CA1812 // MSTest uses this class during runtime
