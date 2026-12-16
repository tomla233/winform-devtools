using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using DiffPlex.DiffBuilder;

namespace DevTools.Tools;

/// <summary>文本对比：左右两栏输入文本，点击「开始对比」打开差异结果窗口。</summary>
public sealed class TextDiffPage : UserControl, IToolPage
{
    private const int ToolbarHeight = 40;
    private const int FooterHeight = 60;
    private const int HeaderHeight = 30;
    private const int MinPanelWidth = 160;
    private const int MaxInputLength = 2_000_000;

    private static readonly Color PanelBackColor = Color.FromArgb(250, 251, 252);

    private readonly GripSplitContainer _split = new GripSplitContainer
    {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Vertical,
    };

    private readonly TextBox _txtLeft = CreateInputBox();

    private readonly TextBox _txtRight = CreateInputBox();

    private readonly OutlineButton _btnClear = new OutlineButton
    {
        Text = "全部清除",
        Width = 100,
        Height = 30,
        ForeColor = UiTheme.TextColor,
        Font = new Font("Microsoft YaHei UI", 9F),
    };

    private readonly OutlineButton _btnCompare = new OutlineButton
    {
        Text = "开始对比",
        Width = 140,
        Height = 36,
        BorderWidth = 2,
        ForeColor = UiTheme.TextColor,
        Font = new Font("Microsoft YaHei UI", 9F),
    };

    private readonly ContextMenuStrip _leftMenu = new ContextMenuStrip();
    private readonly ContextMenuStrip _rightMenu = new ContextMenuStrip();

    public TextDiffPage()
    {
        SuspendLayout();

        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 8.25F);

        _leftMenu.Items.Add("复制", null, (_, _) => _txtLeft.Copy());
        _leftMenu.Items.Add("全选", null, (_, _) => _txtLeft.SelectAll());
        _rightMenu.Items.Add("复制", null, (_, _) => _txtRight.Copy());
        _rightMenu.Items.Add("全选", null, (_, _) => _txtRight.SelectAll());
        _txtLeft.ContextMenuStrip = _leftMenu;
        _txtRight.ContextMenuStrip = _rightMenu;

        _split.Panel1.Controls.Add(BuildPane("原始文本", _txtLeft));
        _split.Panel2.Controls.Add(BuildPane("更改后文本", _txtRight));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.White,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, ToolbarHeight));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, FooterHeight));

        root.Controls.Add(BuildToolbar(), 0, 0);
        root.Controls.Add(_split, 0, 1);
        root.Controls.Add(BuildFooter(), 0, 2);
        Controls.Add(root);

        _btnClear.Click += (_, _) => ClearAll();
        _btnCompare.Click += OnCompare;

        Load += (_, _) => BeginInvoke(new Action(ApplySplitterDistance));
        ResumeLayout(false);
    }

    public string Title => "文本对比";

    private static TextBox CreateInputBox() => new TextBox
    {
        Multiline = true,
        Dock = DockStyle.Fill,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        AcceptsTab = true,
        BorderStyle = BorderStyle.None,
        BackColor = Color.White,
        Font = new Font("Consolas", 9.5F),
        MaxLength = MaxInputLength,
    };

    private void ApplySplitterDistance()
    {
        if (_split.Width < MinPanelWidth * 3)
        {
            return;
        }

        _split.Panel1MinSize = MinPanelWidth;
        _split.Panel2MinSize = MinPanelWidth;
        var distance = _split.Width / 2;
        if (distance > _split.Panel1MinSize && distance < _split.Width - _split.Panel2MinSize)
        {
            _split.SplitterDistance = distance;
        }
    }

    private Control BuildToolbar()
    {
        var toolbar = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(16, 6, 16, 0),
        };

        var hint = new Label
        {
            Text = "在左右两侧输入或粘贴文本，点击「开始对比」查看差异。",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = SystemColors.GrayText,
            Font = new Font("Microsoft YaHei UI", 9.5F),
        };

        _btnClear.Dock = DockStyle.Right;
        _btnClear.Margin = new Padding(0);

        toolbar.Controls.Add(hint);
        toolbar.Controls.Add(_btnClear);
        return toolbar;
    }

    private static Control BuildPane(string title, Control editor)
    {
        var pane = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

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

        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8), BackColor = Color.White };
        host.Controls.Add(editor);

        pane.Controls.Add(host);
        pane.Controls.Add(header);
        return pane;
    }

    private Control BuildFooter()
    {
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 1,
            BackColor = Color.White,
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _btnCompare.Anchor = AnchorStyles.None;
        _btnCompare.Margin = new Padding(0, 0, 0, 8);
        footer.Controls.Add(_btnCompare, 0, 0);
        return footer;
    }

    private void ClearAll()
    {
        _txtLeft.Clear();
        _txtRight.Clear();
        _txtLeft.Focus();
    }

    private async void OnCompare(object? sender, EventArgs e)
    {
        var oldText = _txtLeft.Text;
        var newText = _txtRight.Text;
        if (oldText.Length == 0 && newText.Length == 0)
        {
            ToastPresenter.Show(this, "请先在左右两侧输入文本", false);
            return;
        }

        _btnCompare.Enabled = false;
        _btnClear.Enabled = false;
        _btnCompare.Text = "对比中…";
        try
        {
            var model = await Task.Run(() => SideBySideDiffBuilder.Instance.BuildDiffModel(oldText, newText));
            if (IsDisposed)
            {
                return;
            }

            using var form = new DiffResultForm(model);
            form.ShowDialog(FindForm());
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                ToastPresenter.Show(this, "对比失败：" + ex.Message, false);
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                _btnCompare.Text = "开始对比";
                _btnCompare.Enabled = true;
                _btnClear.Enabled = true;
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _leftMenu.Dispose();
            _rightMenu.Dispose();
        }

        base.Dispose(disposing);
    }
}
