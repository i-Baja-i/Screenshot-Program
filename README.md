# ScreenGrabber

ScreenGrabber is a Windows screenshot tool. Capture a rectangle, pick a window, or grab the active window with a global shortcut.

## Build and run

On Windows with the .NET 10 SDK installed, run these commands from the repository root.

```powershell
dotnet build ScreenGrabber.slnx -c Release
dotnet run --project ScreenGrabber/ScreenGrabber.csproj -c Release --no-build
```

You can also open `ScreenGrabber.slnx` in Visual Studio and start the `ScreenGrabber` project.

Release contains the built application and requires only a folder and to run the exe.

## Capture a screenshot

- **Select area** lets you drag a rectangle around part of the screen.
- **Pick a window** captures the window you click.
- **Active window** captures the foreground window.

Press **Esc** to cancel a selection. Click the preview to show the saved file in File Explorer.

Screenshots go to `Pictures\ScreenGrabber` by default, grouped by application in folders of up to 100 images. In **Settings**, you can change the folder, choose PNG, JPEG, or BMP, and copy captures to the clipboard. All shortcuts start unassigned.

Closing the window leaves ScreenGrabber running in the system tray. Choose **Exit** to quit.
