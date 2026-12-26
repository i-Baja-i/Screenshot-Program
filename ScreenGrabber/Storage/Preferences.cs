using System.Text.Json;
using System.Text.Json.Serialization;
using ScreenGrabber.Capture;
using ScreenGrabber.Windows;

namespace ScreenGrabber.Storage;

[JsonConverter(typeof(JsonStringEnumConverter<ExportFormat>))]
public enum ExportFormat
{
	PNG, JPEG, BMP
}

internal sealed record Preferences
{
	static readonly string Pictures = Environment.GetFolderPath(
		Environment.SpecialFolder.MyPictures, Environment.SpecialFolderOption.DoNotVerify);

	public string Folder { get; init; } = Path.Combine(Pictures, "ScreenGrabber");
	public ExportFormat Format { get; init; } = ExportFormat.PNG;
	public bool Copy { get; init; }
	public Shortcut? AreaKey { get; init; }
	public Shortcut? WindowKey { get; init; }
	public Shortcut? ActiveKey { get; init; }

	public Shortcut? GetShortcut(Mode mode)
	{
		return mode switch
		{
			Mode.Area => AreaKey,
			Mode.Window => WindowKey,
			Mode.Active => ActiveKey,
			_ => throw new ArgumentOutOfRangeException(nameof(mode))
		};
	}

	public Preferences WithShortcut(Mode mode, Shortcut? key)
	{
		return mode switch
		{
			Mode.Area => this with { AreaKey = key },
			Mode.Window => this with { WindowKey = key },
			Mode.Active => this with { ActiveKey = key },
			_ => throw new ArgumentOutOfRangeException(nameof(mode))
		};
	}
}

internal sealed class PreferencesFile(string path)
{
	public static PreferencesFile ForCurrentUser()
	{
		string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		return new PreferencesFile(Path.Combine(local, "ScreenGrabber", "settings.json"));
	}

	public Preferences Read()
	{
		if (!File.Exists(path))
			return new Preferences();

		var settings = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path));
		if (settings == null || string.IsNullOrWhiteSpace(settings.Folder) ||
			!Path.IsPathFullyQualified(settings.Folder) || !Enum.IsDefined(settings.Format))
			throw new InvalidDataException("The saved settings are invalid.");

		return settings;
	}

	public void Write(Preferences settings)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		string pending = path + ".tmp";
		File.WriteAllText(pending, JsonSerializer.Serialize(settings));
		File.Move(pending, path, true);
	}
}
