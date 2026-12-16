using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevTools.Services;

namespace DevTools.Tools;

/// <summary>
/// JSON 格式化：左侧输入（最大 10MB），右侧提供文本（小内容可任意选中、大内容虚拟滚动）、
/// 树形（可折叠）与压缩三种视图；解析在后台线程执行，不阻塞界面。
/// </summary>
public sealed class JsonFormatterPage : UserControl, IToolPage
{
    private const int DebounceIntervalMs = 400;
    private const int LargeDebounceIntervalMs = 900;
    private const int LargeInputThreshold = 256 * 1024;
    private const int MaxInputLength = 16 * 1024 * 1024;
    private const int SelectableTextLimit = 1024 * 1024;
    private const int TreeViewLimit = 1024 * 1024;
    private const int ToolbarHeight = 44;
    private const int HeaderHeight = 30;
    private const int MinPanelWidth = 160;
    private const int RightExtraWidth = 40;

    private static readonly Color PanelBackColor = Color.FromArgb(250, 251, 252);

    private readonly GripSplitContainer _split = new GripSplitContainer
    {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Vertical,
    };

    private readonly TextBox _txtInput = new TextBox
    {
        Multiline = true,
        Dock = DockStyle.Fill,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        AcceptsTab = true,
        BorderStyle = BorderStyle.None,
        BackColor = Color.White,
        Font = new Font("Consolas", 9.5F),
        // TextBox 默认 MaxLength 为 32767，粘贴长 JSON 会被截断导致误报格式错误。
        MaxLength = MaxInputLength + 1,
    };

    private readonly JsonTextView _textView = new JsonTextView
    {
        Dock = DockStyle.Fill,
        Visible = false,
    };

    private readonly JsonVirtualTextView _virtualView = new JsonVirtualTextView
    {
        Dock = DockStyle.Fill,
        Visible = false,
    };

    private readonly JsonTreeView _tree = new JsonTreeView
    {
        Dock = DockStyle.Fill,
        Visible = false,
    };

    private readonly TextBox _txtCompressed = new TextBox
    {
        Multiline = true,
        Dock = DockStyle.Fill,
        ScrollBars = ScrollBars.Both,
        WordWrap = true,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        BackColor = Color.White,
        Font = new Font("Consolas", 9.5F),
        Visible = false,
    };

    private readonly Label _lblMessage = new Label
    {
        Dock = DockStyle.Fill,
        AutoSize = false,
        TextAlign = ContentAlignment.TopLeft,
        Padding = new Padding(14, 14, 14, 14),
        ForeColor = SystemColors.GrayText,
        BackColor = Color.White,
        Font = new Font("Microsoft YaHei UI", 9F),
    };

    private readonly Label _lblHint = new Label
    {
        Text = "文本视图可任意选中复制；树形视图单击选中、双击复制",
        AutoSize = true,
        ForeColor = SystemColors.GrayText,
        Margin = new Padding(6, 8, 0, 0),
    };

    private readonly System.Windows.Forms.Timer _debounceTimer =
        new System.Windows.Forms.Timer { Interval = DebounceIntervalMs };

    private readonly OutlineButton _btnText = new OutlineButton { Text = "文本", Width = 68, Height = 28 };
    private readonly OutlineButton _btnTree = new OutlineButton { Text = "树形", Width = 68, Height = 28 };
    private readonly OutlineButton _btnCompressed = new OutlineButton { Text = "压缩", Width = 68, Height = 28 };
    private readonly OutlineButton _btnExpandAll = new OutlineButton { Text = "展开全部", Width = 76, Height = 28 };
    private readonly OutlineButton _btnCollapseAll = new OutlineButton { Text = "折叠全部", Width = 76, Height = 28 };

    private string _formattedText = string.Empty;
    private string _minifiedText = string.Empty;
    private bool _largeContent;
    private bool _treeAvailable;
    private int _parseVersion;
    private JsonViewMode _viewMode = JsonViewMode.Tree;

    public JsonFormatterPage()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 8.25F);

        _split.Panel1.Controls.Add(BuildInputPanel());
        _split.Panel2.Controls.Add(BuildOutputPanel());
        Controls.Add(_split);

        _tree.CopyFeedback += (_, args) => ShowToast(args.Message, args.Success);
        _virtualView.CopyFeedback += (_, args) => ShowToast(args.Message, args.Success);
        _txtInput.TextChanged += (_, _) =>
        {
            _debounceTimer.Stop();
            _debounceTimer.Interval = _txtInput.TextLength > LargeInputThreshold
                ? LargeDebounceIntervalMs
                : DebounceIntervalMs;
            _debounceTimer.Start();
        };
        _debounceTimer.Tick += (_, _) =>
        {
            _debounceTimer.Stop();
            ParseInput();
        };

        Load += OnPageLoad;
        ClearOutput("在左侧输入 JSON，右侧会自动格式化。文本视图可任意选中复制，树形视图支持折叠。", SystemColors.GrayText);
    }

    public string Title => "JSON 格式化";

    private void OnPageLoad(object? sender, EventArgs e)
    {
        // 布局完成后按比例设置分割条位置，避免拿到中间过程的宽度。
        BeginInvoke(new Action(ApplySplitterDistance));
    }

    private void ApplySplitterDistance()
    {
        if (_split.Width < MinPanelWidth * 3)
        {
            return;
        }

        _split.Panel1MinSize = MinPanelWidth;
        _split.Panel2MinSize = MinPanelWidth;
        // 右侧（格式化结果）默认比左侧（输入）宽约 20px。
        var distance = (_split.Width - _split.SplitterWidth - RightExtraWidth) / 2;
        if (distance > _split.Panel1MinSize && distance < _split.Width - _split.Panel2MinSize)
        {
            _split.SplitterDistance = distance;
        }
    }

    private Control BuildInputPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(0) };

        var header = new Label
        {
            Text = "原始 JSON（输入后右侧自动格式化，最大 16 MB）",
            Dock = DockStyle.Top,
            Height = HeaderHeight,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0),
            BackColor = PanelBackColor,
            ForeColor = SystemColors.GrayText,
        };

        var editor = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = Color.White };
        editor.Controls.Add(_txtInput);

        panel.Controls.Add(editor);
        panel.Controls.Add(header);
        return panel;
    }

    private Control BuildOutputPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

        var toolbar = BuildToolbar();

        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = Color.White };
        host.Controls.Add(_textView);
        host.Controls.Add(_virtualView);
        host.Controls.Add(_tree);
        host.Controls.Add(_txtCompressed);
        host.Controls.Add(_lblMessage);

        panel.Controls.Add(host);
        panel.Controls.Add(toolbar);
        return panel;
    }

    private Control BuildToolbar()
    {
        var toolbar = new Panel { Dock = DockStyle.Top, Height = ToolbarHeight, BackColor = PanelBackColor };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(10, 8, 0, 0),
        };

        buttons.Controls.Add(CreateToolbarButton("复制", OnCopy));

        foreach (var button in new[] { _btnText, _btnTree, _btnCompressed, _btnExpandAll, _btnCollapseAll })
        {
            button.ForeColor = UiTheme.TextColor;
            button.Font = new Font("Microsoft YaHei UI", 8.25F);
            button.Margin = new Padding(0, 0, 8, 0);
            buttons.Controls.Add(button);
        }

        buttons.Controls.Add(_lblHint);

        _btnText.Click += (_, _) => SetViewMode(JsonViewMode.Text);
        _btnTree.Click += (_, _) => SetViewMode(JsonViewMode.Tree);
        _btnCompressed.Click += (_, _) => SetViewMode(JsonViewMode.Compressed);
        _btnExpandAll.Click += (_, _) => _tree.ExpandAll();
        _btnCollapseAll.Click += (_, _) => _tree.CollapseAll();

        toolbar.Controls.Add(buttons);
        return toolbar;
    }

    private Button CreateToolbarButton(string text, EventHandler onClick)
    {
        var button = new OutlineButton
        {
            Text = text,
            AutoSize = false,
            Width = 68,
            Height = 28,
            ForeColor = UiTheme.TextColor,
            Font = new Font("Microsoft YaHei UI", 8.25F),
            Margin = new Padding(0, 0, 8, 0),
        };
        button.Click += onClick;
        return button;
    }

    private void ParseInput()
    {
        var text = _txtInput.Text;
        if (text.Trim().Length == 0)
        {
            ClearOutput("在左侧输入 JSON，右侧会自动格式化。文本视图可任意选中复制，树形视图支持折叠。", SystemColors.GrayText);
            return;
        }

        if (text.Length > MaxInputLength)
        {
            ClearOutput("内容过大（超过 16 MB），暂不支持实时格式化。", Color.Firebrick);
            return;
        }

        var version = Interlocked.Increment(ref _parseVersion);
        var buildTree = text.Length <= TreeViewLimit;
        _lblMessage.Text = "正在解析（" + FormatSize(text.Length) + "）…";
        _lblMessage.ForeColor = SystemColors.GrayText;
        _lblMessage.Visible = true;
        _textView.Visible = false;
        _virtualView.Visible = false;
        _tree.Visible = false;
        _txtCompressed.Visible = false;

        Task.Run(() =>
        {
            var result = JsonParser.Parse(text, buildTree);
            var formatted = string.Empty;
            var minified = string.Empty;
            if (result.Success && result.Token is not null)
            {
                formatted = JsonFormatter.Format(result.Token);
                minified = JsonFormatter.Minify(result.Token);
            }

            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action(() => ApplyParseResult(version, result, formatted, minified)));
            }
            catch (InvalidOperationException)
            {
                // 控件已销毁，忽略后台结果。
            }
        });
    }

    private void ApplyParseResult(int version, JsonParseResult result, string formatted, string minified)
    {
        if (version != _parseVersion || IsDisposed)
        {
            return;
        }

        if (!result.Success || result.Token is null)
        {
            var pathPart = result.Path.Length == 0 ? string.Empty : "（位置 " + result.Path + "）";
            ClearOutput(
                "JSON 格式有误 —— 第 " + result.Line + " 行第 " + result.Column + " 列" + pathPart + "：" + result.Message,
                Color.Firebrick);
            SelectErrorPosition(result.Line, result.Column);
            return;
        }

        _formattedText = formatted;
        _minifiedText = minified;
        _largeContent = formatted.Length > SelectableTextLimit;
        _treeAvailable = result.Root is not null;

        if (result.Root is not null)
        {
            _tree.SetJson(result.Root);
        }
        else
        {
            _tree.Clear();
        }

        _textView.Clear();
        _virtualView.Clear();
        _txtCompressed.Text = string.Empty;
        _lblMessage.Visible = false;

        // 树形视图默认展示；内容过大未构建节点树时回退到文本视图。
        if (_viewMode == JsonViewMode.Tree && !_treeAvailable)
        {
            _viewMode = JsonViewMode.Text;
        }

        ApplyViewMode();
    }

    private void SelectErrorPosition(int line, int column)
    {
        var text = _txtInput.Text;
        var index = 0;
        var currentLine = 1;
        while (index < text.Length && currentLine < line)
        {
            if (text[index] == '\n')
            {
                currentLine++;
            }

            index++;
        }

        index += Math.Max(0, column - 1);
        if (index > text.Length)
        {
            index = text.Length;
        }

        _txtInput.Focus();
        _txtInput.SelectionStart = index;
        _txtInput.SelectionLength = 0;
        _txtInput.ScrollToCaret();
    }

    private void ClearOutput(string message, Color color)
    {
        Interlocked.Increment(ref _parseVersion);
        _formattedText = string.Empty;
        _minifiedText = string.Empty;
        _largeContent = false;
        _treeAvailable = false;
        _tree.Clear();
        _textView.Clear();
        _virtualView.Clear();
        _textView.Visible = false;
        _virtualView.Visible = false;
        _tree.Visible = false;
        _txtCompressed.Text = string.Empty;
        _txtCompressed.Visible = false;
        _lblMessage.Text = message;
        _lblMessage.ForeColor = color;
        _lblMessage.Visible = true;
        UpdateViewButtons();
    }

    private void SetViewMode(JsonViewMode mode)
    {
        if (mode == JsonViewMode.Tree && !_treeAvailable)
        {
            ShowToast("内容较大，已停用树形视图", false);
            return;
        }

        _viewMode = mode;
        ApplyViewMode();
    }

    private void ApplyViewMode()
    {
        if (_formattedText.Length == 0)
        {
            return;
        }

        _lblMessage.Visible = false;
        _tree.Visible = _viewMode == JsonViewMode.Tree;
        _txtCompressed.Visible = _viewMode == JsonViewMode.Compressed && !_largeContent;

        if (_viewMode == JsonViewMode.Text)
        {
            _textView.Visible = !_largeContent;
            _virtualView.Visible = _largeContent;
            if (_largeContent)
            {
                _virtualView.SetText(_formattedText);
            }
            else
            {
                _textView.SetText(_formattedText);
            }
        }
        else if (_viewMode == JsonViewMode.Compressed)
        {
            _textView.Visible = false;
            _virtualView.Visible = _largeContent;
            if (_largeContent)
            {
                _virtualView.SetText(_minifiedText);
            }
            else
            {
                _txtCompressed.Text = _minifiedText;
                _txtCompressed.SelectionStart = 0;
                _txtCompressed.SelectionLength = 0;
            }
        }
        else
        {
            _textView.Visible = false;
            _virtualView.Visible = false;
        }

        UpdateViewButtons();
    }

    private void UpdateViewButtons()
    {
        var hasContent = _formattedText.Length > 0;
        ApplyActiveStyle(_btnText, hasContent && _viewMode == JsonViewMode.Text);
        ApplyActiveStyle(_btnTree, hasContent && _treeAvailable && _viewMode == JsonViewMode.Tree);
        ApplyActiveStyle(_btnCompressed, hasContent && _viewMode == JsonViewMode.Compressed);

        _btnTree.Enabled = hasContent && _treeAvailable;
        var treeMode = hasContent && _viewMode == JsonViewMode.Tree;
        _btnExpandAll.Enabled = treeMode;
        _btnCollapseAll.Enabled = treeMode;

        _lblHint.Text = !hasContent
            ? "文本视图可任意选中复制；树形视图单击选中、双击复制"
            : _largeContent
                ? "内容较大（" + FormatSize(_formattedText.Length) + "），已启用快速浏览：仅支持整段复制"
                : "文本视图可任意选中复制；树形视图单击选中、双击复制";
    }

    private static void ApplyActiveStyle(OutlineButton button, bool active)
    {
        button.BorderWidth = active ? 2 : 1;
        button.BackColor = active ? UiTheme.AccentHoverColor : Color.White;
        button.Invalidate();
    }

    private void OnCopy(object? sender, EventArgs e)
    {
        var text = _viewMode == JsonViewMode.Compressed ? _minifiedText : _formattedText;
        if (text.Length == 0)
        {
            ShowToast("没有可复制的内容", false);
            return;
        }

        try
        {
            Clipboard.SetText(text);
            ShowToast("已复制到剪贴板（" + FormatSize(text.Length) + "）", true);
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            ShowToast("复制失败：" + ex.Message, false);
        }
    }

    private void ShowToast(string message, bool success) => ToastPresenter.Show(this, message, success);

    private static string FormatSize(int length)
    {
        const double Kilo = 1024d;
        if (length < Kilo)
        {
            return length + " 字符";
        }

        return (length / Kilo / Kilo).ToString("0.0") + " MB";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _debounceTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>右侧展示模式。</summary>
    private enum JsonViewMode
    {
        /// <summary>文本视图（小内容可任意选中复制，大内容为虚拟滚动浏览）。</summary>
        Text,

        /// <summary>树形视图（可折叠）。</summary>
        Tree,

        /// <summary>压缩为单行文本。</summary>
        Compressed,
    }
}
