using System.Collections.Generic;
using System.Text.Json;
using ArchiSteamFarm.Core;

namespace ASFPluginConfig;

// The host's own settings, under its own key in ASF.json and described by its own embedded schema
internal static class HostSettings {
	internal const string ConfigKey = nameof(ASFPluginConfig);
	internal const string OptInName = $"{ConfigKey}.{nameof(AllowWritesWithoutIPCPassword)}";
	internal const string MenuEntryName = $"{ConfigKey}.{nameof(InjectMenuEntry)}";

	// Read once per ASF start in OnASFInit; ASF restarts after any ASF.json change
	internal static bool AllowWritesWithoutIPCPassword { get; private set; }

	// On by default: ASF-ui gets a sidebar entry that opens this page. Read once per ASF start, like the opt-in
	internal static bool InjectMenuEntry { get; private set; } = true;

	internal static bool HasIpcPassword => !string.IsNullOrEmpty(ASF.GlobalConfig?.IPCPassword);

	internal static bool WritesAllowed => HasIpcPassword || AllowWritesWithoutIPCPassword;

	// Returns a warning to log when a value is present but not a boolean
	internal static string? Load(IReadOnlyDictionary<string, JsonElement>? additionalConfigProperties) {
		AllowWritesWithoutIPCPassword = false;
		InjectMenuEntry = true;

		if ((additionalConfigProperties == null) || !additionalConfigProperties.TryGetValue(ConfigKey, out JsonElement settings)) {
			return null;
		}

		string? warning = null;

		switch (JsonUtil.Property(settings, nameof(AllowWritesWithoutIPCPassword))?.ValueKind) {
			case null:
			case JsonValueKind.False:
				break;
			case JsonValueKind.True:
				AllowWritesWithoutIPCPassword = true;

				break;
			default:
				warning = $"{OptInName} must be true or false; saving without IPCPassword stays off";

				break;
		}

		switch (JsonUtil.Property(settings, nameof(InjectMenuEntry))?.ValueKind) {
			case null:
			case JsonValueKind.True:
				break;
			case JsonValueKind.False:
				InjectMenuEntry = false;

				break;
			default:
				warning = warning == null ? $"{MenuEntryName} must be true or false; the sidebar entry stays on" : $"{warning}. {MenuEntryName} must be true or false; the sidebar entry stays on";

				break;
		}

		return warning;
	}
}
