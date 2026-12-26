using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ScreenGrabber.Windows;
using Screen = System.Windows.Forms.Screen;

namespace ScreenGrabber.UI;

public partial class Preview : Window
{
	readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(6) };
	readonly string path;
	readonly Rectangle workArea;
	const int MarginPixels = 16;
	const int KeepSizeAndFocus = 0x11;

	internal static BitmapSource MakeThumbnail(Bitmap image)
	{
		const int maxWidth = 640;
		const int maxHeight = 320;

		if (image.Width <= maxWidth && image.Height <= maxHeight)
			return Shell.Source(image);

		double scale = Math.Min((double)maxWidth / image.Width, (double)maxHeight / image.Height);
		int width = Math.Max(1, (int)Math.Round(image.Width * scale));
		int height = Math.Max(1, (int)Math.Round(image.Height * scale));

		using var thumbnail = new Bitmap(width, height);
		using (var graphics = Graphics.FromImage(thumbnail))
		{
			graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
			graphics.DrawImage(image, new Rectangle(0, 0, width, height));
		}

		return Shell.Source(thumbnail);
	}

	internal Preview(string path, BitmapSource thumbnail, Rectangle bounds)
	{
		InitializeComponent();
		this.path = path;
		workArea = Screen.FromRectangle(bounds).WorkingArea;
		Thumbnail.Source = thumbnail;
		var folder = new DirectoryInfo(Path.GetDirectoryName(path)!);
		NameLine.Text = $"{folder.Parent?.Name}  /  {folder.Name}";
		SizeLine.Text = $"{bounds.Width} × {bounds.Height}    ·    Show in folder";
		timer.Tick += (_, _) => Close();
		Closed += (_, _) =>
		{
			timer.Stop();
			Thumbnail.Source = null;
		};
	}

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		Place();
	}

	void Place()
	{
		var handle = new WindowInteropHelper(this).Handle;
		// baj@ Moving to a different monitor can change the preview scale.
		Desktop.SetWindowPos(handle, -1, workArea.Left, workArea.Top, 0, 0, KeepSizeAndFocus);
		double scale = System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
		int x = workArea.Right - (int)Math.Ceiling((Width + MarginPixels) * scale);
		int y = workArea.Bottom - (int)Math.Ceiling((Height + MarginPixels) * scale);
		Desktop.SetWindowPos(handle, -1, x, y, 0, 0, KeepSizeAndFocus);
		timer.Start();
	}

	void Pause(object sender, RoutedEventArgs e) => timer.Stop();
	void Resume(object sender, RoutedEventArgs e) => timer.Start();
	void Dismiss(object sender, RoutedEventArgs e) => Close();

	void OpenImage(object sender, RoutedEventArgs e)
	{
		Close();
		try
		{
			Shell.Reveal(path);
		}
		catch (Exception error) when (error is IOException or ExternalException or UnauthorizedAccessException)
		{
			MessageBox.Show(error.Message, "ScreenGrabber");
		}
	}
}
