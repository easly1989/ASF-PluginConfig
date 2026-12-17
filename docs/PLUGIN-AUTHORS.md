# Add a settings form to your ASF plugin

ASF-PluginConfig builds a settings page for your plugin from one JSON file that you embed in your DLL. You write no UI
code and reference no shared assembly. This guide goes from nothing to a working form, one step at a time. The
[README](../README.md#for-plugin-authors-the-schema-contract) is the complete reference for every keyword; here you
get the path through it, with [ASF-Notifier](https://github.com/easly1989/ASF-Notifier) as a real example.

You need an ASF plugin that already builds, and an ASF with the ASF-PluginConfig plugin installed (see the README's
[Install](../README.md#install)).

## 1. Decide where your settings live

Pick one of two places. The choice is one line in your schema, and it decides what your plugin has to read.

| | `asf-json` (the default) | `file` |
|---|---|---|
| Global settings | your key in `ASF.json` | `global` in `config/plugins/<AssemblyName>.json` |
| Per-bot settings | your key in `config/<bot>.json` | `bots.<bot>` in the same file |
| Your plugin reads them | from the dictionary ASF hands to `OnASFInit` and `OnBotInitModules`; no new code | from the file, with about 60 lines you copy from the README |
| Secrets | `GET /Api/ASF` returns `ASF.json` as stored, secrets included | no endpoint serves the file |
| After a save | ASF restarts (or the bot, for bot settings) | ASF restarts, or your plugin applies the change itself (`"reload": "live"`) |

Take `asf-json` when you have no secrets and want no new code. Take `file` when a secret, such as a token, would
otherwise sit in `ASF.json`. ASF-Notifier keeps a Matrix access token, so it uses `file`.

## 2. Write `config.schema.json`

Create the file next to your `.csproj`. This is the shape of ASF-Notifier's, shortened:

```json
{
	"$schema": "https://json-schema.org/draft/2020-12/schema",
	"title": "ASF-Notifier",
	"description": "Sends ASF notifications to a Matrix room.",
	"configKey": "ASFNotifier",
	"storage": "file",
	"formatVersion": 1,
	"reload": "restart",
	"global": {
		"type": "object",
		"properties": {
			"Enabled": { "type": "boolean", "title": "Enabled", "default": true },
			"Matrix": {
				"type": "object",
				"title": "Matrix",
				"properties": {
					"HomeserverUrl": { "type": "string", "format": "uri", "title": "Homeserver URL" },
					"AccessToken": { "type": "string", "writeOnly": true, "title": "Access token" }
				}
			},
			"DisconnectedNotifyAfterMinutes": { "type": "integer", "minimum": 1, "maximum": 1440, "default": 5 }
		}
	},
	"bot": {
		"type": "object",
		"properties": { "Enabled": { "type": "boolean", "default": true } }
	}
}
```

- `configKey` is the name of your settings. For `asf-json` it is your key in `ASF.json` and in the bot files. It cannot be
  one of ASF's own settings.
- `global` describes the settings of the whole ASF, `bot` those of one bot. You need at least one of them.
- `storage`, `formatVersion` and `reload` are for the `file` choice of step 1. Leave all three out for `asf-json`.
- Use only the keywords in the README's [table](../README.md#for-plugin-authors-the-schema-contract). A schema with any
  other keyword, for example `additionalProperties`, `pattern` or `oneOf`, is ignored in full.

## 3. Embed it in your DLL

Add this to your `.csproj`. The `LogicalName` is fixed: the host looks for exactly this resource name.

```xml
<ItemGroup>
	<EmbeddedResource Include="config.schema.json" LogicalName="$(AssemblyName).config.schema.json" />
</ItemGroup>
```

## 4. Read the settings in your plugin

With `asf-json`, ASF already passes your key to the two methods you may have today. Read your `configKey` from the
dictionary, as the snippet does:

```csharp
public Task OnASFInit(IReadOnlyDictionary<string, JsonElement>? additionalConfigProperties = null, CancellationToken cancellationToken = default) {
	if (additionalConfigProperties?.TryGetValue("MyPlugin", out JsonElement settings) == true) {
		// map settings to your options
	}

	return Task.CompletedTask;
}
```

`OnBotInitModules` receives the same kind of dictionary for each bot.

With `file`, copy the reader from the README's [settings file section](../README.md#for-plugin-authors-a-settings-file-of-your-own)
and call it from the same two methods. The file is the only place your plugin stores its settings (an environment variable may still override a field). It does not
depend on this host: a user who installs only your plugin writes `config/plugins/<AssemblyName>.json` by hand, and
your README's Quick start says so. ASF-Notifier does exactly this in
[`SettingsFile.cs`](https://github.com/easly1989/ASF-Notifier/blob/main/ASFNotifier/SettingsFile.cs): it reads
`config/plugins/ASFNotifier.json` and no other file. An `ASFNotifier` key left in `ASF.json` or in a bot config is
ignored and logs a warning that names the key, never a value. Its token also comes from an environment variable first when one is set,
which the field's `description` says, because the host cannot see environment variables.

If your plugin had settings in `ASF.json` before you moved to `file`, the form starts empty, because the host shows
the file, not the old key, and each save writes one scope (global, or one bot) into the file. Say in your changelog and README that the old
object goes under `global` (and each bot's under `bots.<name>`) in the new file, and that the old keys are deleted.

## 5. Try it

1. Build your plugin and copy it to ASF's `plugins/<YourPlugin>/` folder, next to `plugins/ASFPluginConfig/`.
2. Start ASF. The host logs one line per start: `ASFPluginConfig ... loaded, page at /plugin-config/, N config schema(s) found`.
   Your plugin is counted if its schema is valid.
3. Open `http://<asf-host>:1242/plugin-config/`, unlock it with ASF's IPC password and open your plugin's card.

If your plugin is missing, ASF's log says why. An invalid schema is reported by name and keyword, for example
`Config schema of ASFNotifier is invalid and ignored: global.properties.Events: unsupported keyword 'additionalProperties'`.
Fix the schema and restart ASF.

The repository's [`ASFPluginConfig.Demo`](../ASFPluginConfig.Demo) project is a plugin that does nothing but embed a
schema: copy it when you want to experiment without touching your own plugin.

## 6. What the page builds from your schema

| Your schema | The page shows |
|---|---|
| `title`, `description` | the label (the property name if there is no title) and a hint under the field |
| `string` | a text box; `"format": "uri"` makes it a URL box |
| `string` with `"writeOnly": true` | a password box with a *stored* or *not set* badge. The value never returns to the page. Empty keeps the stored value; *Remove the stored value* deletes it |
| `integer`, `number` | a number box limited by `minimum` and `maximum` |
| `boolean` with a `default` | a checkbox |
| `boolean` without a `default` | *Not set / Yes / No*. *Not set* leaves the key out, which suits a bot value that inherits the global one |
| `enum` | a drop-down list |
| `array` of strings, numbers or booleans | a text area, one value per line |
| `object` inside `properties` | a group with its title as the heading, which nests |
| `required` | *(required)* in the label, and the save is refused while the field is empty |
| `default` | a text or number box shows *Default: x* as a placeholder; a checkbox starts at it; a drop-down labels the empty choice *Default (x)* |

Saving checks the value against your schema first and writes nothing until every field passes. Empty optional fields
are left out of the file, so your plugin's own defaults apply. Keys your schema does not know are kept as they are.

## 7. Checklist before you release

- The `LogicalName` of the resource is `$(AssemblyName).config.schema.json`.
- Every keyword in the schema is in the README's table. Run your plugin once and read the `schema(s) found` line.
- A secret is a `string` with `writeOnly`, not a `string` in a field the page can show. It cannot sit inside an array.
- A SteamID is a `string`: a browser loses digits of integers above 2^53, and the host refuses to save such an `integer`.
- ASF's OS-specific builds are trimmed. If you read a file yourself, test your plugin in one, as the
  [ASF-Notifier workflow](https://github.com/easly1989/ASF-Notifier/blob/main/.github/workflows/trimmed-asf.yml) does.
- With `file` storage, tell your users to create `config/plugins/<AssemblyName>.json` empty with the mode they want
  (for example `chmod 600`) before they save a secret in it.
- With `file` storage, your plugin reads that file and nothing else, and your Quick start shows how to write it by hand.
  If you moved from a key in `ASF.json`, the changelog says where the old object goes.

## ASF-Notifier as the worked example

[ASF-Notifier](https://github.com/easly1989/ASF-Notifier) is a plugin that sends ASF notifications to a Matrix room.
It follows this guide end to end:

- Its [`config.schema.json`](https://github.com/easly1989/ASF-Notifier/blob/main/ASFNotifier/config.schema.json) chooses
  `file` storage and describes a global part (Matrix connection, a number, a group of event switches) and a per-bot part.
- Its `.csproj` embeds the schema with the fixed resource name.
- Its [`SettingsFile.cs`](https://github.com/easly1989/ASF-Notifier/blob/main/ASFNotifier/SettingsFile.cs) is the reader
  of step 4, called from `OnASFInit` and `OnBotInitModules`.
- A test in its suite checks every keyword of the schema against the list the host accepts, so a schema the host would
  ignore fails the build instead of reaching users.

Its global settings, with the Matrix access token stored (its value is never sent back):

<img src="https://github.com/easly1989/ASF-PluginConfig/blob/1e3b5c85782bd9da9086a344721cd112be6948af/43/notifier-global-light.png?raw=true" alt="ASF-Notifier's global settings form: Enabled, the Matrix group with a stored access token, a number field and the Events group" width="420">

The settings of one bot, where each event can be left unset to inherit the global value:

<img src="https://github.com/easly1989/ASF-PluginConfig/blob/1e3b5c85782bd9da9086a344721cd112be6948af/43/notifier-bot-light.png?raw=true" alt="ASF-Notifier's per-bot form with a bot picker and the Events group" width="420">
