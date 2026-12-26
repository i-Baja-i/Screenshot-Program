using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenGrabber.Windows;

internal static class Shell
{
	[DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
	static extern int SHParseDisplayName(string path, nint context, out nint item, uint mask, out uint attributes);

	[DllImport("shell32.dll", ExactSpelling = true)]
	static extern int SHOpenFolderAndSelectItems(nint item, uint count, nint children, uint flags);

	public static void ShowFolder(string folder)
	{
		Directory.CreateDirectory(folder);
		Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
	}

	public static void Reveal(string path)
	{
		if (!File.Exists(path))
			throw new FileNotFoundException("This screenshot was moved or deleted.");
		Marshal.ThrowExceptionForHR(SHParseDisplayName(path, 0, out var item, 0, out _));
		try
		{
			Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(item, 0, 0, 0));
		}
		finally
		{
			Marshal.FreeCoTaskMem(item);
		}
	}

	public static BitmapSource Source(Bitmap bitmap)
	{
		var area = new Rectangle(Point.Empty, bitmap.Size);
		var data = bitmap.LockBits(area, ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
		try
		{
			var source = BitmapSource.Create(area.Width, area.Height, 96, 96, PixelFormats.Bgr32, null,
				data.Scan0, data.Stride * area.Height, data.Stride);
			source.Freeze();
			return source;
		}
		finally { bitmap.UnlockBits(data); }
	}
}
