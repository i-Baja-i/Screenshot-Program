using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ScreenGrabber.Storage;

internal static class Archive
{
	const int BatchSize = 100;
	static readonly Dictionary<string, Batch> batches = new(StringComparer.OrdinalIgnoreCase);
	readonly record struct Batch(int Number, int Next, DateTime RootWrite, DateTime FolderWrite);

	static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();

	public static string Save(Bitmap image, string application, Preferences settings, DateTime when)
	{
		string root = Path.Combine(settings.Folder, AppFolder(application));
		var (folder, batch, slot) = NextSlot(root);
		string extension = settings.Format == ExportFormat.JPEG ? "jpg" : settings.Format.ToString().ToLowerInvariant();
		string path = Path.Combine(folder, $"{slot:D3}_{when:yyyyMMdd_HHmmss_fff}.{extension}");
		string temp = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");

		// baj@ Publish only complete images.
		try
		{
			using (var output = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				WriteImage(output, image, settings.Format);
			}

			File.Move(temp, path);
		}
		finally
		{
			File.Delete(temp);
		}

		batches[root] = new Batch(batch, slot + 1, Directory.GetLastWriteTimeUtc(root), Directory.GetLastWriteTimeUtc(folder));
		return path;
	}

	internal static string AppFolder(string name)
	{
		string clean = string.Concat(name.Select(c => InvalidChars.Contains(c) ? '_' : c));
		clean = clean[..Math.Min(100, clean.Length)].Trim().TrimEnd('.');
		if (clean.Length == 0)
			return "Desktop";

		if (Regex.IsMatch(clean, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)", RegexOptions.IgnoreCase))
			return "_" + clean;

		return clean;
	}

	static (string Folder, int Batch, int Slot) NextSlot(string root)
	{
		int batch = 1;
		if (batches.TryGetValue(root, out var saved) &&
			Directory.GetLastWriteTimeUtc(root) == saved.RootWrite)
		{
			batch = saved.Number;
			string current = Path.Combine(root, batch.ToString("D3"));
			if (Directory.GetLastWriteTimeUtc(current) == saved.FolderWrite)
			{
				if (saved.Next <= BatchSize)
					return (current, batch, saved.Next);

				batch = checked(batch + 1);
			}
		}
		else
		{
			Directory.CreateDirectory(root);
			foreach (string folder in Directory.EnumerateDirectories(root))
			{
				string name = Path.GetFileName(folder);
				if (int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
					&& number > batch && name == number.ToString("D3"))
					batch = number;
			}
		}

		while (true)
		{
			string folder = Path.Combine(root, batch.ToString("D3"));
			Directory.CreateDirectory(folder);
			int slot = GetNextSlot(folder);
			if (slot <= BatchSize)
				return (folder, batch, slot);

			batch = checked(batch + 1);
		}
	}

	static int GetNextSlot(string folder)
	{
		int count = 0;
		int last = 0;

		foreach (string path in Directory.EnumerateFiles(folder))
		{
			string extension = Path.GetExtension(path).ToLowerInvariant();
			if (extension is not (".png" or ".jpg" or ".jpeg" or ".bmp"))
				continue;
			count++;

			// baj@ Keep the sequence if an earlier image was removed.
			string name = Path.GetFileName(path);
			if (name.Length < 4 || name[3] != '_')
				continue;
			if (int.TryParse(name.AsSpan(0, 3), out int number) && number <= BatchSize)
				last = Math.Max(last, number);
		}

		return Math.Max(count, last) + 1;
	}

	static void WriteImage(Stream output, Bitmap image, ExportFormat format)
	{
		switch (format)
		{
			case ExportFormat.PNG:
				image.Save(output, ImageFormat.Png);
				break;

			case ExportFormat.JPEG:
				var jpeg = ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == ImageFormat.Jpeg.Guid);
				using (var options = new EncoderParameters(1))
				{
					options.Param[0] = new EncoderParameter(Encoder.Quality, 94L);
					image.Save(output, jpeg, options);
				}
				break;

			case ExportFormat.BMP:
				image.Save(output, ImageFormat.Bmp);
				break;

			default:
				throw new ArgumentOutOfRangeException(nameof(format));
		}
	}
}
