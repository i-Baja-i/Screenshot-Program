using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using ScreenGrabber.Windows;

namespace ScreenGrabber.Capture;

public enum Mode
{
	Area = 1, Window, Active
}

internal sealed record Shot(Bitmap Pixels, Rectangle Bounds, string Application) : IDisposable
{
	public void Dispose()
	{
		Pixels.Dispose();
	}
}

internal static class CaptureSession
{
	public static async Task<Shot?> Take(Mode mode, Target? active, bool waitForHide)
	{
		if (waitForHide)
			await WaitForDesktop();

		if (mode == Mode.Active)
		{
			Target? target = active ?? Desktop.Active();
			if (!target.HasValue)
				throw new InvalidOperationException("Bring a window to the front and try again.");

			return CaptureWindow(target.Value);
		}

		Target selected;
		var desktop = Desktop.Bounds;
		var windows = Desktop.Windows();

		// baj@ The frozen desktop has no alpha channel to keep.
		using (var screen = Desktop.Grab(desktop, PixelFormat.Format24bppRgb))
		using (var selector = new Selector(screen, desktop, windows, mode == Mode.Window))
		{
			if (selector.ShowDialog() != DialogResult.OK)
				return null;

			if (mode == Mode.Area)
				return selector.CropArea();

			if (selector.SelectedWindow is not Target window)
				return null;

			selected = window;
		}

		await WaitForDesktop();
		return CaptureWindow(selected);
	}

	static async Task WaitForDesktop()
	{
		// baj@ Let the hide animation finish before reading screen pixels.
		await Task.Delay(145);
		Desktop.DwmFlush();
	}

	static Shot CaptureWindow(Target target)
	{
		Target? current = Desktop.Describe(target.Handle);
		if (current is not Target live || live.Application != target.Application)
			throw new InvalidOperationException("The selected window is no longer available.");

		if (!Desktop.IsForeground(live) && !Desktop.IsExposed(live))
			throw new InvalidOperationException("Bring the selected window to the front and try again.");

		return new Shot(Desktop.Grab(live.Bounds), live.Bounds, live.Application);
	}
}
