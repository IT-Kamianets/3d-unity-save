using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ITKamianets.Engine.Save
{
	/// <summary>
	/// Local save slots for one game, one JSON file per slot under
	/// <c>Application.persistentDataPath/&lt;gameId&gt;/&lt;slot&gt;.json</c>.
	/// The file is an envelope (3d-save-schema) around a payload the game defines and versions.
	/// </summary>
	public sealed class SaveStore
	{
		/// <summary>Version of the envelope, the <c>schemaVersion</c> field of 3d-save-schema.</summary>
		public const int SchemaVersion = 1;

		readonly string _directory;
		readonly bool _keepBackup;

		public string GameId { get; }

		/// <param name="gameId">Stable id of the game, for example <c>hippodrome</c>.</param>
		/// <param name="rootDirectory">Where the game's folder is made; the persistent data path when null.</param>
		/// <param name="keepBackup">Keep the previous good save of a slot beside it (<c>&lt;slot&gt;.backup.json</c>) each time it is replaced.</param>
		public SaveStore(string gameId, string rootDirectory = null, bool keepBackup = false)
		{
			_keepBackup = keepBackup;
			if (!IsValidGameId(gameId)) throw new ArgumentException("gameId must match ^[a-z0-9][a-z0-9-]*$ (3d-save-schema), for example hippodrome", nameof(gameId));
			GameId = gameId;
			_directory = Path.Combine(rootDirectory ?? Application.persistentDataPath, gameId);
		}

		/// <summary>A game id as 3d-save-schema allows it: lowercase letters, digits and dashes, starting with a letter or digit.</summary>
		public static bool IsValidGameId(string gameId)
		{
			if (string.IsNullOrEmpty(gameId) || gameId.Length > 64) return false;
			if (!IsLowerOrDigit(gameId[0])) return false;
			foreach (var c in gameId)
				if (!IsLowerOrDigit(c) && c != '-') return false;
			return true;
		}

		/// <summary>
		/// A slot name that is safe as a file name: letters, digits, '.', '_' and '-', starting with a letter or digit, at most 64
		/// characters, no "..". Anything else (a path, "../x") is refused.
		/// </summary>
		public static bool IsValidSlot(string slot)
		{
			if (string.IsNullOrEmpty(slot) || slot.Length > 64 || slot.Contains("..")) return false;
			if (!char.IsLetterOrDigit(slot[0]) || slot[0] > 127) return false;
			foreach (var c in slot)
				if (c > 127 || !(char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-')) return false;
			return !slot.EndsWith(".backup", StringComparison.OrdinalIgnoreCase);
		}

		static bool IsLowerOrDigit(char c) => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');

		public string PathFor(string slot) => Path.Combine(_directory, slot + ".json");

		public bool Exists(string slot) => File.Exists(PathFor(slot));

		public string BackupPathFor(string slot) => Path.Combine(_directory, slot + ".backup.json");

		public bool BackupExists(string slot) => File.Exists(BackupPathFor(slot));

		/// <summary>
		/// Writes the slot: to a temporary file first, then swapped in, so a crash never leaves half a save.
		/// </summary>
		/// <param name="payloadVersion">Version of the game's own payload; raise it when its shape changes.</param>
		public SaveStatus Save<T>(string slot, T payload, int payloadVersion = 1)
		{
			if (!IsValidSlot(slot))
			{
				Debug.LogWarning($"[Save] '{slot}' is not a valid slot name.");
				return SaveStatus.InvalidId;
			}

			try
			{
				// The schema's payload is an object: a number or a list on its own is the game's mistake, not a save.
				var payloadToken = payload == null ? new JObject() : JToken.FromObject(payload);
				if (!(payloadToken is JObject))
				{
					Debug.LogWarning($"[Save] slot '{slot}': the payload must be an object, not {payloadToken.Type}.");
					return SaveStatus.PayloadMismatch;
				}

				Directory.CreateDirectory(_directory);
				var envelope = new JObject
				{
					["schemaVersion"] = SchemaVersion,
					["gameId"] = GameId,
					["slotId"] = slot,
					["savedAt"] = DateTime.UtcNow.ToString("o"),
					["payloadVersion"] = payloadVersion,
					["payload"] = payloadToken,
				};
				var path = PathFor(slot);
				var temp = path + ".tmp";
				WriteDurably(temp, envelope.ToString(Formatting.Indented));
				if (File.Exists(path))
				{
					// The swap itself keeps the previous good save as the backup, in the same step.
					var backup = _keepBackup && IsReadable(path) ? BackupPathFor(slot) : null;
					File.Replace(temp, path, backup);
				}
				else
				{
					File.Move(temp, path);
				}
				return SaveStatus.Ok;
			}
			catch (Exception e)
			{
				Debug.LogWarning($"[Save] could not write slot '{slot}': {e.Message}");
				return SaveStatus.IoError;
			}
		}

		/// <summary>
		/// Reads the slot. A save with an older payload version goes through <paramref name="migrate"/>
		/// (old payload, its version → current payload); without it such a save is reported as unsupported.
		/// An unreadable file is renamed aside, never deleted.
		/// </summary>
		public SaveResult<T> Load<T>(string slot, int currentPayloadVersion = 1, Func<JToken, int, T> migrate = null)
			=> IsValidSlot(slot) ? Read(PathFor(slot), GameId, currentPayloadVersion, migrate, true) : new SaveResult<T>(SaveStatus.InvalidId, default, "not a valid slot name");

		/// <summary>
		/// Reads the backup of a slot (the save before the last one, needs <c>keepBackup</c>). A damaged backup is reported as
		/// <see cref="SaveStatus.Corrupt"/> and left where it is.
		/// </summary>
		public SaveResult<T> LoadBackup<T>(string slot, int currentPayloadVersion = 1, Func<JToken, int, T> migrate = null)
			=> IsValidSlot(slot) ? Read(BackupPathFor(slot), GameId, currentPayloadVersion, migrate, false) : new SaveResult<T>(SaveStatus.InvalidId, default, "not a valid slot name");

		/// <summary>Writes the text and flushes it to the disk itself, not only to the OS cache, before the file is swapped in.</summary>
		static void WriteDurably(string path, string text)
		{
			var bytes = new System.Text.UTF8Encoding(false).GetBytes(text);
			using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				stream.Write(bytes, 0, bytes.Length);
				stream.Flush(true);
			}
		}

		/// <summary>Parses JSON without turning date-like strings into dates: a payload string stays exactly what the game saved.</summary>
		static JToken ParseExact(string text)
		{
			using (var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None, FloatParseHandling = FloatParseHandling.Double })
			{
				var token = JToken.ReadFrom(reader);
				// Trailing content after the envelope means the file is damaged.
				if (reader.Read() && reader.TokenType != JsonToken.Comment) throw new JsonReaderException("unexpected content after the save");
				return token;
			}
		}

		static bool IsReadable(string path)
		{
			try { return ParseExact(File.ReadAllText(path)) is JObject envelope && envelope["payload"] != null; }
			catch (Exception) { return false; }
		}

		static SaveResult<T> Read<T>(string path, string gameId, int currentPayloadVersion, Func<JToken, int, T> migrate, bool setAsideWhenCorrupt)
		{
			if (!File.Exists(path)) return new SaveResult<T>(SaveStatus.NotFound, default);

			string text;
			try { text = File.ReadAllText(path); }
			catch (Exception e) { return new SaveResult<T>(SaveStatus.IoError, default, e.Message); }

			// First the envelope: if it cannot be read, the file is damaged.
			JToken payload;
			int version;
			try
			{
				if (!(ParseExact(text) is JObject envelope)) throw new JsonException("the save is not an object");
				if (envelope["schemaVersion"] == null) throw new JsonException("no schemaVersion");
				var schema = (int)envelope["schemaVersion"];
				version = (int?)envelope["payloadVersion"] ?? 1;
				if (schema > SchemaVersion || version > currentPayloadVersion)
					return new SaveResult<T>(SaveStatus.UnsupportedVersion, default, $"saved by a newer version (schema {schema}, payload {version})");
				// A save of another game (a file copied into the wrong folder) is left where it is.
				var savedGame = envelope["gameId"]?.Type == JTokenType.String ? (string)envelope["gameId"] : null;
				if (savedGame != null && savedGame != gameId)
					return new SaveResult<T>(SaveStatus.InvalidId, default, $"saved by another game ({savedGame})");
				payload = envelope["payload"];
				if (payload == null) throw new JsonException("no payload");
				if (!(payload is JObject))
					return new SaveResult<T>(SaveStatus.PayloadMismatch, default, $"the payload is {payload.Type}, not an object");
			}
			catch (Exception e)
			{
				if (setAsideWhenCorrupt) KeepCorrupt(path);
				return new SaveResult<T>(SaveStatus.Corrupt, default, e.Message);
			}

			// Then the game's payload: the file is fine, so whatever goes wrong here leaves it in place. Load never throws.
			try
			{
				if (version < currentPayloadVersion)
				{
					if (migrate == null) return new SaveResult<T>(SaveStatus.UnsupportedVersion, default, $"payload version {version} needs a migration");
					return new SaveResult<T>(SaveStatus.Ok, migrate(payload, version));
				}
				return new SaveResult<T>(SaveStatus.Ok, payload.ToObject<T>());
			}
			catch (Exception e)
			{
				return new SaveResult<T>(SaveStatus.PayloadMismatch, default, e.Message);
			}
		}

		public void Delete(string slot)
		{
			if (!IsValidSlot(slot)) return;
			var path = PathFor(slot);
			if (File.Exists(path)) File.Delete(path);
			var backup = BackupPathFor(slot);
			if (File.Exists(backup)) File.Delete(backup);
		}

		static void KeepCorrupt(string path)
		{
			try
			{
				var aside = path.Substring(0, path.Length - ".json".Length) + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + ".json";
				File.Move(path, aside);
			}
			catch (Exception e)
			{
				Debug.LogWarning($"[Save] could not set aside a corrupt save: {e.Message}");
			}
		}
	}
}
