using System.Threading;
using System.Windows;
using ScreenGrabber.UI;

namespace ScreenGrabber;

public partial class App : Application
{
	EventWaitHandle? reopen;
	RegisteredWaitHandle? listener;

	protected override void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);
		reopen = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ScreenGrabber.Show.1", out bool first);
		if (!first)
		{
			reopen.Set();
			Shutdown();
			return;
		}

		var window = new MainWindow();
		MainWindow = window;
		window.Show();
		listener = ThreadPool.RegisterWaitForSingleObject(reopen, (_, _) =>
			Dispatcher.InvokeAsync(window.Restore), null, Timeout.Infinite, false);
	}

	protected override void OnExit(ExitEventArgs e)
	{
		listener?.Unregister(null);
		reopen?.Dispose();
		base.OnExit(e);
	}
}
