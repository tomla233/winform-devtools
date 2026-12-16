using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DevTools.Tools;

namespace DevTools;

/// <summary>主窗口：左侧工具导航 + 右侧工具内容区。</summary>
public sealed class MainForm : Form
{
    private const int NavWidth = 200;
    private const int NavCollapsedWidth = 56;
    private const int NavItemHeight = 44;
    private const int NavIconSize = 24;
    private const int NavIconLeft = 14;
    private const int NavTextLeft = 48;
    private const int NavAccentWidth = 3;

    private static readonly Color NavBackColor = Color.FromArgb(248, 249, 251);
    private static readonly Color NavSelectedBackColor = Color.FromArgb(232, 240, 254);
    private static readonly Color NavSelectedTextColor = Color.FromArgb(22, 119, 255);
    private static readonly Color NavTextColor = Color.FromArgb(48, 49, 51);
    private static readonly Color SeparatorColor = Color.FromArgb(228, 231, 237);

    private readonly List<ToolEntry> _tools = new List<ToolEntry>
    {
        new ToolEntry("JSON 格式化", ToolIconKind.Json, () => new JsonFormatterPage()),
        new ToolEntry("号码生成器", ToolIconKind.Numbers, () => new NumberGeneratorPage()),
        new ToolEntry("URL 编解码", ToolIconKind.Link, () => new UrlCodecPage()),
        new ToolEntry("Cron 表达式", ToolIconKind.Clock, () => new CronGeneratorPage()),
        new ToolEntry("文本对比", ToolIconKind.Diff, () => new TextDiffPage()),
    };

    private readonly Dictionary<string, UserControl> _pages = new Dictionary<string, UserControl>();

    private readonly ListBox _lstTools = new ListBox
    {
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None,
        DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = NavItemHeight,
        IntegralHeight = false,
        BackColor = NavBackColor,
        Font = new Font("Microsoft YaHei UI", 10F),
    };

    private readonly Panel _host = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

    private readonly NavToggle _btnNavToggle = new NavToggle();

    private readonly ToolTip _navToolTip = new ToolTip();

    private TableLayoutPanel? _root;
    private bool _navCollapsed;
    private int _navToolTipIndex = -1;

    public MainForm()
    {
        Text = "winform-devtools";
        Font = new Font("Microsoft YaHei UI", 9F);
        ClientSize = new Size(1200, 760);
        MinimumSize = new Size(1040, 680);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.White;
        Icon = AppIcon.Load();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, NavWidth));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root = root;

        root.Controls.Add(BuildNavPanel(), 0, 0);
        root.Controls.Add(_host, 1, 0);
        Controls.Add(root);

        _lstTools.DrawItem += OnNavDrawItem;
        _lstTools.SelectedIndexChanged += OnToolChanged;
        _lstTools.MouseMove += OnNavMouseMove;
        _btnNavToggle.Click += (_, _) => ToggleNav();
        _navToolTip.SetToolTip(_btnNavToggle, "收起导航");

        if (_lstTools.Items.Count > 0)
        {
            _lstTools.SelectedIndex = 0;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        // 先让窗体完成一次布局，确保内容区尺寸已确定，再预热各工具页。
        PerformLayout();

        // 窗体尚未显示时预热全部工具页：创建句柄并跑一次可见布局，用户看不到过程，
        // 首次切换时不再逐块创建控件、也不会出现渐进加载。
        PreloadPages();
    }

    private Control BuildNavPanel()
    {
        var nav = new Panel { Dock = DockStyle.Fill, BackColor = NavBackColor };

        var separator = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = SeparatorColor };

        foreach (var tool in _tools)
        {
            _lstTools.Items.Add(tool);
        }

        nav.Controls.Add(_lstTools);
        nav.Controls.Add(_btnNavToggle);
        nav.Controls.Add(separator);
        return nav;
    }

    /// <summary>折叠/展开左侧导航：折叠后仅显示工具图标，图标仍可点击切换工具。</summary>
    private void ToggleNav()
    {
        _navCollapsed = !_navCollapsed;

        if (_root is not null)
        {
            _root.ColumnStyles[0].Width = _navCollapsed ? NavCollapsedWidth : NavWidth;
            _root.PerformLayout();
        }

        _btnNavToggle.Collapsed = _navCollapsed;
        _navToolTip.SetToolTip(_btnNavToggle, _navCollapsed ? "展开导航" : "收起导航");

        _navToolTipIndex = -1;
        _navToolTip.SetToolTip(_lstTools, string.Empty);
        _lstTools.Invalidate();
    }

    private void OnNavMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_navCollapsed)
        {
            if (_navToolTipIndex >= 0)
            {
                _navToolTipIndex = -1;
                _navToolTip.SetToolTip(_lstTools, string.Empty);
            }

            return;
        }

        var index = _lstTools.IndexFromPoint(e.Location);
        if (index == _navToolTipIndex)
        {
            return;
        }

        _navToolTipIndex = index;
        var title = index >= 0 && index < _lstTools.Items.Count
            ? ((ToolEntry)_lstTools.Items[index]!).Title
            : string.Empty;
        _navToolTip.SetToolTip(_lstTools, title);
    }

    private void OnNavDrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _lstTools.Items.Count)
        {
            return;
        }

        var entry = (ToolEntry)_lstTools.Items[e.Index]!;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        using (var background = new SolidBrush(selected ? NavSelectedBackColor : NavBackColor))
        {
            e.Graphics.FillRectangle(background, e.Bounds);
        }

        if (selected)
        {
            using var accent = new SolidBrush(NavSelectedTextColor);
            e.Graphics.FillRectangle(
                accent,
                new Rectangle(e.Bounds.Left, e.Bounds.Top + 8, NavAccentWidth, e.Bounds.Height - 16));
        }

        var iconLeft = _navCollapsed
            ? e.Bounds.Left + (e.Bounds.Width - NavIconSize) / 2
            : e.Bounds.Left + NavIconLeft;
        var iconBounds = new Rectangle(
            iconLeft,
            e.Bounds.Top + (e.Bounds.Height - NavIconSize) / 2,
            NavIconSize,
            NavIconSize);

        ToolIcons.Draw(e.Graphics, entry.IconKind, iconBounds, selected ? NavSelectedTextColor : NavTextColor);

        if (_navCollapsed)
        {
            return;
        }

        var textBounds = new Rectangle(
            e.Bounds.Left + NavTextLeft,
            e.Bounds.Top,
            e.Bounds.Width - NavTextLeft - 8,
            e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            entry.Title,
            e.Font ?? Font,
            textBounds,
            selected ? NavSelectedTextColor : NavTextColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }

    private void OnToolChanged(object? sender, EventArgs e)
    {
        if (_lstTools.SelectedItem is not ToolEntry entry)
        {
            return;
        }

        var page = EnsurePage(entry);

        _host.SuspendLayout();
        SuspendLayout();
        try
        {
            foreach (Control control in _host.Controls)
            {
                control.Visible = ReferenceEquals(control, page);
            }

            page.BringToFront();
        }
        finally
        {
            ResumeLayout(false);
            _host.ResumeLayout(false);
        }

        _host.PerformLayout();
        _lstTools.Invalidate();
    }

    /// <summary>预热全部工具页（创建控件 + 创建句柄 + 完成首次布局）。</summary>
    private void PreloadPages()
    {
        foreach (var tool in _tools)
        {
            WarmUpPage(EnsurePage(tool));
        }
    }

    /// <summary>预热页面：创建全部子控件句柄，并让页面可见一次以完成首次布局。</summary>
    private static void WarmUpPage(UserControl page)
    {
        CreateHandles(page);

        var wasVisible = page.Visible;
        page.Visible = true;
        page.PerformLayout();
        page.Visible = wasVisible;
    }

    private static void CreateHandles(Control control)
    {
        foreach (Control child in control.Controls)
        {
            CreateHandles(child);
        }

        // 访问 Handle 会强制创建窗口句柄（即使控件当前不可见）。
        _ = control.Handle;
    }

    private UserControl EnsurePage(ToolEntry entry)
    {
        if (_pages.TryGetValue(entry.Title, out var cached))
        {
            return cached;
        }

        _host.SuspendLayout();
        SuspendLayout();
        try
        {
            var page = entry.Factory();
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            _host.Controls.Add(page);
            _pages.Add(entry.Title, page);
            return page;
        }
        finally
        {
            ResumeLayout(false);
            _host.ResumeLayout(false);
        }
    }

    /// <summary>导航项：工具名称与页面工厂（首次选中时懒加载）。</summary>
    private sealed class ToolEntry
    {
        public ToolEntry(string title, ToolIconKind iconKind, Func<UserControl> factory)
        {
            Title = title;
            IconKind = iconKind;
            Factory = factory;
        }

        public string Title { get; }

        public ToolIconKind IconKind { get; }

        public Func<UserControl> Factory { get; }

        public override string ToString() => Title;
    }
}
