using System.Collections.Generic;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ASFPluginConfig.Tests;

#pragma warning disable CA1812 // MSTest uses this class during runtime
[TestClass]
[DoNotParallelize]
internal sealed class HostSettingsTests {
	[TestCleanup]
	public void Cleanup() => HostSettings.Load(null);

	[TestMethod]
	internal void OffWhenAbsent() {
		Assert.IsNull(HostSettings.Load(null));
		Assert.IsFalse(HostSettings.AllowWritesWithoutIPCPassword);
		Assert.IsNull(HostSettings.Load(Settings("""{ "Other": true }""")));
		Assert.IsFalse(HostSettings.AllowWritesWithoutIPCPassword);
	}

	[TestMethod]
	internal void OnOnlyWhenTrue() {
		Assert.IsNull(HostSettings.Load(Settings("""{ "ASFPluginConfig": { "AllowWritesWithoutIPCPassword": true } }""")));
		Assert.IsTrue(HostSettings.AllowWritesWithoutIPCPassword);
		Assert.IsTrue(HostSettings.WritesAllowed, "no IPCPassword in tests, so only the opt-in allows writes");

		Assert.IsNull(HostSettings.Load(Settings("""{ "ASFPluginConfig": { "AllowWritesWithoutIPCPassword": false } }""")));
		Assert.IsFalse(HostSettings.AllowWritesWithoutIPCPassword);
		Assert.IsFalse(HostSettings.WritesAllowed);
	}

	[TestMethod]
	internal void AValueThatIsNotABooleanStaysOffAndWarns() {
		string? warning = HostSettings.Load(Settings("""{ "ASFPluginConfig": { "AllowWritesWithoutIPCPassword": "yes" } }"""));

		Assert.IsFalse(HostSettings.AllowWritesWithoutIPCPassword);
		Assert.IsNotNull(warning);
		Assert.Contains("AllowWritesWithoutIPCPassword", warning);
	}

	[TestMethod]
	internal void TheMenuEntryIsOnUnlessTurnedOff() {
		Assert.IsNull(HostSettings.Load(null));
		Assert.IsTrue(HostSettings.InjectMenuEntry);

		Assert.IsNull(HostSettings.Load(Settings("""{ "ASFPluginConfig": { "InjectMenuEntry": false } }""")));
		Assert.IsFalse(HostSettings.InjectMenuEntry);

		Assert.IsNull(HostSettings.Load(Settings("""{ "ASFPluginConfig": { "InjectMenuEntry": true } }""")));
		Assert.IsTrue(HostSettings.InjectMenuEntry);
	}

	[TestMethod]
	internal void AMenuEntryValueThatIsNotABooleanStaysOnAndWarns() {
		string? warning = HostSettings.Load(Settings("""{ "ASFPluginConfig": { "InjectMenuEntry": "no", "AllowWritesWithoutIPCPassword": "yes" } }"""));

		Assert.IsTrue(HostSettings.InjectMenuEntry);
		Assert.IsNotNull(warning);
		Assert.Contains("InjectMenuEntry", warning);
		Assert.Contains("AllowWritesWithoutIPCPassword", warning, "one bad value must not hide the other's warning");
	}

	[TestMethod]
	internal void TheScriptTagGoesInTheHeadAndNowhereElse() {
		string? html = MenuEntryStartupFilter.WithScriptTag("<html><head><title>ASF</title></head><body><div id=\"app\"></div></body></html>");

		Assert.AreEqual($"<html><head><title>ASF</title>{MenuEntryStartupFilter.ScriptTag}</head><body><div id=\"app\"></div></body></html>", html);
		Assert.IsNull(MenuEntryStartupFilter.WithScriptTag("{ \"not\": \"html\" }"));
	}

	[TestMethod]
	internal void TheHostShipsAValidSchemaForItsOwnSetting() {
		List<string> errors = [];

		SchemaCatalog catalog = SchemaCatalog.Load([typeof(HostSettings).Assembly], errors.Add);

		Assert.IsEmpty(errors);
		Assert.AreEqual(HostSettings.ConfigKey, catalog.Schemas[0].ConfigKey);
	}

	internal static Dictionary<string, JsonElement> Settings(string json) {
		Dictionary<string, JsonElement> settings = [];

		foreach (JsonProperty property in SchemaValidatorTests.Parse(json).EnumerateObject()) {
			settings[property.Name] = property.Value.Clone();
		}

		return settings;
	}
}
#pragma warning restore CA1812 // MSTest uses this class during runtime
