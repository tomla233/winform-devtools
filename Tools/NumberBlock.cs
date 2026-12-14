using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>号码区块：标题、可选选项区、号码列表与重新生成按钮。</summary>
public sealed class NumberBlock : UserControl
{
    private const int HeaderHeight = 38;
    private const int ActionRowHeight = 50;

    private static readonly Color NumberTextColor = Color.FromArgb(32, 33, 36);

    private readonly Func<IReadOnlyList<string>> _generator;
    private readonly Action<bool, string> _copyFeedback;
    private readonly TableLayoutPanel _optionsHost;
    private readonly NumberListView _numbers = new NumberListView { Dock = DockStyle.Fill };

    public NumberBlock(string title, Func<IReadOnlyList<string>> generator, Action<bool, string> copyFeedback)
    {
        SuspendLayout();

        _generator = generator;
        _copyFeedback = copyFeedback;

        Dock = DockStyle.Fill;
        BorderStyle = BorderStyle.FixedSingle;
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 8.25F);
        Margin = new Padding(6);
        DoubleBuffered = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.White,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, HeaderHeight));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, ActionRowHeight));

        _optionsHost = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0),
            Padding = new Padding(8, 0, 8, 6),
        };

        _numbers.RowClicked += OnNumberClicked;

        root.Controls.Add(BuildHeader(title), 0, 0);
        root.Controls.Add(_optionsHost, 0, 1);
        root.Controls.Add(BuildNumberList(), 0, 2);
        root.Controls.Add(BuildActionRow(), 0, 3);
        Controls.Add(root);

        Regenerate();
        ResumeLayout(false);
    }

    /// <summary>挂载选项区（每个区块最多一个选项控件）。</summary>
    public void SetOptions(Control options)
    {
        options.Dock = DockStyle.Fill;
        options.Margin = new Padding(0);
        _optionsHost.Controls.Clear();
        _optionsHost.Controls.Add(options, 0, 0);
    }

    /// <summary>重新随机生成全部号码，并清除已复制标记。</summary>
    public void Regenerate()
    {
        IReadOnlyList<string> values;
        try
        {
            values = _generator();
        }
        catch (Exception ex)
        {
            _copyFeedback(false, "生成失败：" + ex.Message);
            return;
        }

        _numbers.SetValues(values);
    }

    private Control BuildHeader(string title)
    {
        var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

        var caption = new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0),
            Font = new Font("Microsoft YaHei UI", 9.75F, FontStyle.Bold),
            ForeColor = NumberTextColor,
        };

        header.Controls.Add(caption);
        return header;
    }

    private Control BuildActionRow()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Margin = new Padding(0),
        };

        var regenerate = new OutlineButton
        {
            Text = "重新生成",
            Dock = DockStyle.Fill,
            BorderWidth = 2,
            Font = new Font("Microsoft YaHei UI", 9F),
        };
        regenerate.Click += (_, _) => Regenerate();

        host.Controls.Add(regenerate);
        return host;
    }

    private Control BuildNumberList()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = new Padding(0),
            Padding = new Padding(8, 0, 8, 8),
        };

        host.Controls.Add(_numbers);
        return host;
    }

    private void OnNumberClicked(object? sender, NumberRowEventArgs e)
    {
        try
        {
            Clipboard.SetText(e.Value);
            _numbers.MarkCopied(e.Index);
            _copyFeedback(true, "复制成功");
        }
        catch (ExternalException ex)
        {
            _copyFeedback(false, "复制失败：" + ex.Message);
        }
        catch (ThreadStateException ex)
        {
            _copyFeedback(false, "复制失败：" + ex.Message);
        }
    }
}
