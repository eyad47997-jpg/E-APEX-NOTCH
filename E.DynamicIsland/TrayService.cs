using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace E.DynamicIsland;

public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Icon _loadedIcon;
    private readonly ContextMenuStrip _menu;
    public TrayService(Action open, Action studio, Action toggleVisibility, Action exit)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "app.ico");
        _loadedIcon = File.Exists(path) ? new Icon(path) : Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application;
        _menu = new ContextMenuStrip();
        _menu.Items.Add("إظهار الجزيرة", null, (_, _) => open());
        _menu.Items.Add("لوحة التحكم الكاملة", null, (_, _) => studio());
        _menu.Items.Add("تبديل الظهور الدائم", null, (_, _) => toggleVisibility());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("خروج", null, (_, _) => exit());
        _icon = new NotifyIcon { Icon = _loadedIcon, Text = "E APEX NOTCH · EYAD", ContextMenuStrip = _menu, Visible = true };
        _icon.DoubleClick += (_, _) => open();
    }
    public void Dispose() { _icon.Visible = false; _icon.Dispose(); _menu.Dispose(); _loadedIcon.Dispose(); }
    public void Notify(string title, string message)
    {
        _icon.BalloonTipTitle = title;
        _icon.BalloonTipText = message;
        _icon.ShowBalloonTip(7000);
    }
}
