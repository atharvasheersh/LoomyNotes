using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

namespace ProductivitySidebar;

public partial class App : Application
{
    private Mutex? _instance;
    private bool _ownsMutex;
    private bool _quitting;
    private EventWaitHandle? _showRequest;
    private RegisteredWaitHandle? _showListener;
    private Forms.NotifyIcon? _tray;
    private Icon? _trayIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Create the signal first so a second launch can always ask the first to show.
        _showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\ProductivitySidebar.Show");
        _instance = new Mutex(false, "Local\\ProductivitySidebar.Instance");
        try
        {
            _ownsMutex = _instance.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            _ownsMutex = true;
        }

        if (!_ownsMutex)
        {
            _showRequest.Set();
            Shutdown();
            return;
        }

        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProductivitySidebar");
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolderOption.DoNotVerify);
        if (string.IsNullOrEmpty(documents))
            documents = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");
        string defaultHistory = Path.Combine(documents, "productivity-sidebar");
        var sidebar = new MainWindow(new NoteStore(dataDirectory, defaultHistory));
        MainWindow = sidebar;
        sidebar.Closing += (_, args) =>
        {
            if (_quitting)
                return;

            args.Cancel = true;
            Dispatcher.InvokeAsync(sidebar.Hide);
        };

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Show sidebar", null, (_, _) => sidebar.ShowSidebar());
        menu.Items.Add("Open history folder", null, (_, _) => sidebar.OpenHistory());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) =>
        {
            _quitting = true;
            Shutdown();
        });

        _trayIcon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        _tray = new Forms.NotifyIcon
        {
            Icon = _trayIcon ?? SystemIcons.Application,
            Text = "Productivity Sidebar",
            ContextMenuStrip = menu,
            Visible = true
        };
        _tray.MouseClick += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Left)
                sidebar.ToggleSidebar();
        };

        _showListener = ThreadPool.RegisterWaitForSingleObject(_showRequest,
            (_, _) => Dispatcher.InvokeAsync(sidebar.ShowSidebar), null, Timeout.Infinite, false);
        sidebar.ShowSidebar();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showListener?.Unregister(null);
        _showRequest?.Dispose();
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.ContextMenuStrip?.Dispose();
            _tray.Dispose();
        }

        _trayIcon?.Dispose();
        if (_ownsMutex)
            _instance?.ReleaseMutex();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
