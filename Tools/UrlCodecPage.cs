using System;
using System.Drawing;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>URL 编解码：上方输入文本域、下方结果文本域，中间为操作按钮。</summary>
public sealed class UrlCodecPage : UserControl, IToolPage
{
    private const int HeaderHeight = 30;
    private const int ButtonRowHeight = 58;
    private const int ButtonWidth = 108;
    private const int ButtonHeight = 34;
    private const int DividerThickness = 2;
    private const int MaxInputLength = 1024 * 1024;

    private static readonly Color DividerColor = Color.FromArgb(188, 196, 208);
    private static readonly Color PanelBackColor = Color.FromArgb(250, 251, 252);
    private static readonly Color DangerColor = Color.Firebrick;

    private readonly TextBox _txtInput = new TextBox
    {
        Multiline = true,
        Dock = DockStyle.Fill,
        ScrollBars = ScrollBars.Both,
        WordWrap = true,
        AcceptsTab = true,
        BorderStyle = BorderStyle.None,
        BackColor = Color.White,
        Font = new Font("Consolas", 9.5F),
        // TextBox 默认 MaxLength 为 32767，避免粘贴长文本被截断。
        MaxLength = MaxInputLength,
    };

    private readonly TextBox _txtOutput = new TextBox
    {
        Multiline = true,
        Dock = DockStyle.Fill,
        ScrollBars = ScrollBars.Both,
        WordWrap = true,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        BackColor = Color.White,
        Font = new Font("Consolas", 9.5F),
    };

    private readonly Label _lblStatus = new Label
    {
        Text = "编码使用 UTF-8 百分号编码，解码兼容 '+' 表示空格。",
        AutoSize = true,
        ForeColor = SystemColors.GrayText,
        Margin = new Padding(16, 10, 0, 0),
    };

    public UrlCodecPage()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 8.25F);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.White,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, ButtonRowHeight));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        root.Controls.Add(BuildEditorPanel("输入文本", _txtInput), 0, 0);
        root.Controls.Add(BuildButtonRow(), 0, 1);
        root.Controls.Add(BuildEditorPanel("结果", _txtOutput), 0, 2);
        Controls.Add(root);
    }

    public string Title => "URL 编解码";

    private static Control BuildEditorPanel(string title, TextBox editor)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

        var header = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = HeaderHeight,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0),
            BackColor = PanelBackColor,
            ForeColor = SystemColors.GrayText,
        };

        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = Color.White };
        host.Controls.Add(editor);

        panel.Controls.Add(host);
        panel.Controls.Add(header);
        return panel;
    }

    private Control BuildButtonRow()
    {
        var row = new Panel { Dock = DockStyle.Fill, BackColor = PanelBackColor };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(10, 12, 0, 0),
        };

        buttons.Controls.Add(CreateButton("URL 编码", OnEncode, UiTheme.TextColor, UiTheme.AccentColor));
        buttons.Controls.Add(CreateButton("URL 解码", OnDecode, UiTheme.TextColor, UiTheme.AccentColor));
        buttons.Controls.Add(CreateButton("⇄ 交换", OnSwap, UiTheme.TextColor, UiTheme.AccentColor));
        buttons.Controls.Add(CreateButton("清空", OnClear, DangerColor, DangerColor, 2));

        var statusHost = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
        };
        statusHost.Controls.Add(_lblStatus);

        var topDivider = new Panel { Dock = DockStyle.Top, Height = DividerThickness, BackColor = DividerColor };
        var bottomDivider = new Panel { Dock = DockStyle.Bottom, Height = DividerThickness, BackColor = DividerColor };

        row.Controls.Add(statusHost);
        row.Controls.Add(buttons);
        row.Controls.Add(topDivider);
        row.Controls.Add(bottomDivider);
        return row;
    }

    private static Button CreateButton(string text, EventHandler onClick, Color foreColor, Color borderColor, int borderWidth = 1)
    {
        var button = new OutlineButton
        {
            Text = text,
            Width = ButtonWidth,
            Height = ButtonHeight,
            ForeColor = foreColor,
            BorderColor = borderColor,
            BorderWidth = borderWidth,
            Margin = new Padding(0, 0, 10, 0),
            Font = new Font("Microsoft YaHei UI", 9F),
        };
        button.Click += onClick;
        return button;
    }

    private void OnEncode(object? sender, EventArgs e)
    {
        try
        {
            _txtOutput.Text = Uri.EscapeDataString(_txtInput.Text);
            SetStatus("编码完成。", SystemColors.GrayText);
        }
        catch (UriFormatException ex)
        {
            SetStatus("编码失败：" + ex.Message, DangerColor);
        }
    }

    private void OnDecode(object? sender, EventArgs e)
    {
        try
        {
            _txtOutput.Text = Uri.UnescapeDataString(_txtInput.Text.Replace("+", "%20"));
            SetStatus("解码完成。", SystemColors.GrayText);
        }
        catch (UriFormatException ex)
        {
            SetStatus("解码失败：" + ex.Message, DangerColor);
        }
    }

    private void OnSwap(object? sender, EventArgs e)
    {
        var input = _txtInput.Text;
        _txtInput.Text = _txtOutput.Text;
        _txtOutput.Text = input;
        SetStatus("已交换输入与结果。", SystemColors.GrayText);
    }

    private void OnClear(object? sender, EventArgs e)
    {
        _txtInput.Clear();
        _txtOutput.Clear();
        SetStatus("已清空。", SystemColors.GrayText);
        _txtInput.Focus();
    }

    private void SetStatus(string message, Color color)
    {
        _lblStatus.Text = message;
        _lblStatus.ForeColor = color;
    }
}
