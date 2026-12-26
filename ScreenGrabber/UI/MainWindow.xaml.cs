using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using ScreenGrabber.Capture;
using ScreenGrabber.Storage;
using ScreenGrabber.Windows;
using Forms = System.Windows.Forms;

namespace ScreenGrabber.UI;

public partial class MainWindow : Window
{
	readonly PreferencesFile file;
	Preferences settings;
	Forms.NotifyIcon? tray;
	Shortcuts? shortcuts;
	Preview? preview;
	bool isBusy;
	bool isExiting;

	public MainWindow() : this(PreferencesFile.ForCurrentUser())
	{
	}

	internal MainWindow(PreferencesFile file)
	{
		this.file = file;
		InitializeComponent();
		MaxHeight = SystemParameters.WorkArea.Height;
		MaxWidth = SystemParameters.WorkArea.Width;

		try
		{
			settings = file.Read();
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
		{
			settings = new Preferences();
			Loaded += (_, _) => Report("Could not load settings. " + error.Message);
		}

		DisplaySettings();
	}

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		RegisterShortcuts();
		CreateTrayIcon();
	}

	void CreateTrayIcon()
	{
		var menu = new Forms.ContextMenuStrip();
		menu.Items.Add("Open ScreenGrabber", null, (_, _) => Restore());
		menu.Items.Add("Select area", null, async (_, _) => await RunCapture(Mode.Area));
		menu.Items.Add("Pick a window", null, async (_, _) => await RunCapture(Mode.Window));
		menu.Items.Add("Active window", null, async (_, _) => await RunCapture(Mode.Active, fromTray: true));
		menu.Items.Add("Open folder", null, (_, _) => ShowFolder());
		menu.Items.Add(new Forms.ToolStripSeparator());
		menu.Items.Add("Exit ScreenGrabber", null, (_, _) => Exit());

		tray = new Forms.NotifyIcon
		{
			Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
			Text = "ScreenGrabber",
			ContextMenuStrip = menu,
			Visible = true
		};
		tray.MouseClick += (_, args) =>
		{
			if (args.Button == Forms.MouseButtons.Left)
				Restore();
		};
	}

	async void StartCapture(object sender, RoutedEventArgs e)
	{
		var button = (Button)sender;
		await RunCapture((Mode)button.Tag);
	}

	async Task RunCapture(Mode mode, bool fromTray = false)
	{
		if (isBusy || isExiting)
			return;

		isBusy = true;
		bool panelOpen = IsVisible && WindowState != WindowState.Minimized;
		bool restorePanel = panelOpen && IsActive;
		bool waitForHide = panelOpen || preview != null || fromTray;
		try
		{
			Target? active = null;
			if (mode == Mode.Active && !fromTray)
				active = Desktop.Active();

			preview?.Close();
			Hide();

			using var shot = await CaptureSession.Take(mode, active, waitForHide);
			if (shot == null)
				return;

			var options = settings;
			var capturedAt = DateTime.Now;
			var (path, thumbnail) = await Task.Run(() =>
			{
				string saved = Archive.Save(shot.Pixels, shot.Application, options, capturedAt);
				return (saved, Preview.MakeThumbnail(shot.Pixels));
			});

			restorePanel = false;
			preview = new Preview(path, thumbnail, shot.Bounds);
			preview.Closed += (_, _) => preview = null;
			preview.Show();

			if (options.Copy)
				CopyImageToClipboard(shot);
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException
			or InvalidOperationException or ExternalException or ArgumentException)
		{
			Report(error.Message);
		}
		finally
		{
			isBusy = false;
			if (restorePanel)
				Restore();
		}
	}

	static void CopyImageToClipboard(Shot shot)
	{
		try
		{
			Clipboard.SetImage(Shell.Source(shot.Pixels));
		}
		catch (ExternalException)
		{
			Report("Saved the image, but the clipboard was busy.");
		}
	}

	void DisplaySettings()
	{
		FolderPath.Text = settings.Folder;
		SettingsPath.Text = settings.Folder;
		Summary.Text = $"{settings.Format}    /    Native resolution";
		Png.IsChecked = settings.Format == ExportFormat.PNG;
		Jpeg.IsChecked = settings.Format == ExportFormat.JPEG;
		Bmp.IsChecked = settings.Format == ExportFormat.BMP;
		CopyImage.IsChecked = settings.Copy;
	}

	bool SaveSettings(Preferences next)
	{
		if (settings == next)
			return true;

		try
		{
			file.Write(next);
			settings = next;
			DisplaySettings();
			return true;
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException)
		{
			DisplaySettings();
			Report("Could not save settings. " + error.Message);
			return false;
		}
	}

	void ChangeFolder(object sender, RoutedEventArgs e)
	{
		var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a screenshot folder" };
		if (Directory.Exists(settings.Folder))
			dialog.InitialDirectory = settings.Folder;

		isBusy = true;
		try
		{
			if (dialog.ShowDialog(this) == true)
				SaveSettings(settings with { Folder = dialog.FolderName });
		}
		finally
		{
			isBusy = false;
		}
	}

	void ChangeFormat(object sender, RoutedEventArgs e)
	{
		var option = (RadioButton)sender;
		SaveSettings(settings with { Format = (ExportFormat)option.Tag });
	}

	void ToggleCopy(object sender, RoutedEventArgs e)
	{
		SaveSettings(settings with { Copy = CopyImage.IsChecked == true });
	}

	void OpenFolder(object sender, RoutedEventArgs e)
	{
		ShowFolder();
	}

	void ShowFolder()
	{
		try
		{
			Shell.ShowFolder(settings.Folder);
		}
		catch (Exception error) when (error is IOException or Win32Exception or UnauthorizedAccessException)
		{
			Report("Could not open the screenshot folder. " + error.Message);
		}
	}

	static void Report(string message)
	{
		MessageBox.Show(message, "ScreenGrabber", MessageBoxButton.OK, MessageBoxImage.Warning);
	}

	internal void Restore()
	{
		if (isBusy || isExiting)
			return;

		Show();
		WindowState = WindowState.Normal;
		Activate();
	}

	void Minimize(object sender, RoutedEventArgs e)
	{
		WindowState = WindowState.Minimized;
	}

	void HideWindow(object sender, RoutedEventArgs e)
	{
		Hide();
	}

	void ExitApp(object sender, RoutedEventArgs e)
	{
		Exit();
	}

	void Exit()
	{
		if (isBusy)
			return;

		isExiting = true;
		Application.Current.Shutdown();
	}

	protected override void OnClosing(CancelEventArgs e)
	{
		if (!isExiting)
		{
			e.Cancel = true;
			Hide();
		}
		base.OnClosing(e);
	}

	protected override void OnClosed(EventArgs e)
	{
		shortcuts?.Dispose();
		tray?.ContextMenuStrip?.Dispose();
		tray?.Icon?.Dispose();
		tray?.Dispose();
		base.OnClosed(e);
	}
}
