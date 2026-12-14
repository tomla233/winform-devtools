using System;
using System.Drawing;
using System.Windows.Forms;
using DevTools.Services;

namespace DevTools.Tools;

/// <summary>Cron 表达式生成器：支持 Quartz/Linux 双方言，图形化生成表达式并计算未来 5 次执行时间。</summary>
public sealed class CronGeneratorPage : UserControl, IToolPage
{
    private const int ResultCount = 5;
    private const int HeaderHeight = 30;
    private const int InputRowHeight = 46;
    private const int ModeRowHeight = 34;
    private const int StatusHeight = 30;
    private const int PresetHeaderHeight = 30;
    private const int MinPanelWidth = 220;
    private const int HourMin = 0;
    private const int HourMax = 23;
    private const int MinuteMin = 0;
    private const int MinuteMax = 59;
    private const int DayMin = 1;
    private const int DayMax = 31;

    private const string QuartzDefaultExpression = "0 0 9 * * ?";
    private const string LinuxDefaultExpression = "0 9 * * *";

    private static readonly Color PanelBackColor = Color.FromArgb(250, 251, 252);
    private static readonly Color TextColor = Color.FromArgb(48, 49, 51);

    private static readonly string[] WeekdayNames =
    {
        "周一", "周二", "周三", "周四", "周五", "周六", "周日",
    };

    private readonly GripSplitContainer _split = new GripSplitContainer
    {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Vertical,
    };

    private readonly RadioButton _rbQuartz = new RadioButton
    {
        Text = "Quartz（6 位：秒 分 时 日 月 周）",
        AutoSize = true,
        Checked = true,
        Margin = new Padding(10, 4, 16, 0),
    };

    private readonly RadioButton _rbLinux = new RadioButton
    {
        Text = "Linux（5 位：分 时 日 月 周）",
        AutoSize = true,
        Margin = new Padding(0, 4, 0, 0),
    };

    private readonly TextBox _txtCron = new TextBox
    {
        Text = QuartzDefaultExpression,
        Dock = DockStyle.Fill,
        Font = new Font("Consolas", 10F),
    };

    private readonly OutlineButton _btnCalculate = new OutlineButton
    {
        Text = "计算",
        Width = 88,
        Height = 30,
        BorderWidth = 2,
        ForeColor = TextColor,
        Font = new Font("Microsoft YaHei UI", 9F),
    };

    private readonly ComboBox _cboFrequency = new ComboBox
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 92,
        Margin = new Padding(0, 2, 8, 0),
    };

    private readonly NumericUpDown _numHour = new NumericUpDown
    {
        Minimum = HourMin,
        Maximum = HourMax,
        Value = 9,
        Width = 48,
        Margin = new Padding(2, 2, 8, 0),
    };

    private readonly NumericUpDown _numMinute = new NumericUpDown
    {
        Minimum = MinuteMin,
        Maximum = MinuteMax,
        Value = 0,
        Width = 48,
        Margin = new Padding(2, 2, 8, 0),
    };

    private readonly ComboBox _cboWeekday = new ComboBox
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 76,
        Margin = new Padding(2, 2, 8, 0),
    };

    private readonly NumericUpDown _numDay = new NumericUpDown
    {
        Minimum = DayMin,
        Maximum = DayMax,
        Value = 1,
        Width = 48,
        Margin = new Padding(2, 2, 8, 0),
    };

    private readonly OutlineButton _btnGenerate = new OutlineButton
    {
        Text = "生成",
        Width = 88,
        Height = 28,
        ForeColor = TextColor,
        Font = new Font("Microsoft YaHei UI", 9F),
        Margin = new Padding(0, 2, 0, 0),
    };

    private readonly ListBox _lstResults = new ListBox
    {
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None,
        IntegralHeight = false,
        Font = new Font("Consolas", 10F),
        BackColor = Color.White,
    };

    private readonly Label _lblStatus = new Label
    {
        Text = "输入表达式后点击「计算」，展示最近 5 次执行时间。",
        Dock = DockStyle.Fill,
        AutoSize = false,
        Height = StatusHeight,
        TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = SystemColors.GrayText,
    };

    private readonly CronPresetListBox _lstPresets = new CronPresetListBox
    {
        Dock = DockStyle.Fill,
    };

    public CronGeneratorPage()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 8.25F);

        foreach (var frequency in new[]
        {
            CronFrequency.EveryMinute,
            CronFrequency.EveryHour,
            CronFrequency.EveryDay,
            CronFrequency.EveryWeek,
            CronFrequency.EveryMonth,
        })
        {
            _cboFrequency.Items.Add(new FrequencyOption(frequency));
        }

        foreach (var weekday in WeekdayNames)
        {
            _cboWeekday.Items.Add(weekday);
        }

        _cboFrequency.SelectedIndex = (int)CronFrequency.EveryDay;
        _cboWeekday.SelectedIndex = 0;

        _split.Panel1.Controls.Add(BuildCalculatorPanel());
        _split.Panel2.Controls.Add(BuildPresetPanel());
        Controls.Add(_split);

        _btnCalculate.Click += OnCalculate;
        _btnGenerate.Click += OnGenerate;
        _cboFrequency.SelectedIndexChanged += (_, _) => UpdateGeneratorState();
        _rbQuartz.CheckedChanged += OnModeChanged;
        _rbLinux.CheckedChanged += OnModeChanged;
        _txtCron.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter)
            {
                return;
            }

            e.SuppressKeyPress = true;
            OnCalculate(null, EventArgs.Empty);
        };

        _lstPresets.DoubleClick += OnPresetActivated;
        _lstPresets.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter)
            {
                return;
            }

            e.SuppressKeyPress = true;
            OnPresetActivated(null, EventArgs.Empty);
        };

        Load += OnPageLoad;

        UpdateGeneratorState();
        ReloadPresets();
    }

    public string Title => "Cron 表达式";

    private void OnPageLoad(object? sender, EventArgs e)
    {
        // 生成器按钮与相邻输入控件等高，避免按钮显大。
        _btnGenerate.Height = _numHour.Height;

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
        var distance = (int)(_split.Width * 0.6);
        if (distance > _split.Panel1MinSize && distance < _split.Width - _split.Panel2MinSize)
        {
            _split.SplitterDistance = distance;
        }
    }

    private Control BuildCalculatorPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            BackColor = Color.White,
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, ModeRowHeight));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, HeaderHeight));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, InputRowHeight));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, HeaderHeight));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, StatusHeight));

        panel.Controls.Add(BuildModeRow(), 0, 0);
        panel.Controls.Add(CreateHeader("Cron 表达式（回车可直接计算）"), 0, 1);
        panel.Controls.Add(BuildInputRow(), 0, 2);
        panel.Controls.Add(BuildGeneratorGroup(), 0, 3);
        panel.Controls.Add(CreateHeader("最近 5 次执行时间"), 0, 4);
        panel.Controls.Add(_lstResults, 0, 5);
        panel.Controls.Add(_lblStatus, 0, 6);
        return panel;
    }

    private Control BuildModeRow()
    {
        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = PanelBackColor,
        };

        row.Controls.Add(_rbQuartz);
        row.Controls.Add(_rbLinux);
        return row;
    }

    private Control BuildInputRow()
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.White,
            Padding = new Padding(0, 6, 0, 6),
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // 输入框与按钮等高、垂直居中，避免按钮比输入框显大。
        _txtCron.Dock = DockStyle.None;
        _txtCron.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _txtCron.Margin = new Padding(0, 0, 8, 0);

        _btnCalculate.Height = _txtCron.PreferredHeight;
        _btnCalculate.Anchor = AnchorStyles.Right;
        _btnCalculate.Margin = new Padding(0);

        row.Controls.Add(_txtCron, 0, 0);
        row.Controls.Add(_btnCalculate, 1, 0);
        return row;
    }

    private Control BuildGeneratorGroup()
    {
        var group = new GroupBox
        {
            Text = "表达式生成器",
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(8, 4, 8, 8),
            Padding = new Padding(8, 4, 8, 6),
        };

        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0),
        };

        row.Controls.Add(new Label { Text = "频率", AutoSize = true, Margin = new Padding(0, 4, 2, 0) });
        row.Controls.Add(_cboFrequency);
        row.Controls.Add(new Label { Text = "时", AutoSize = true, Margin = new Padding(0, 4, 0, 0) });
        row.Controls.Add(_numHour);
        row.Controls.Add(new Label { Text = "分", AutoSize = true, Margin = new Padding(0, 4, 0, 0) });
        row.Controls.Add(_numMinute);
        row.Controls.Add(new Label { Text = "星期", AutoSize = true, Margin = new Padding(0, 4, 0, 0) });
        row.Controls.Add(_cboWeekday);
        row.Controls.Add(new Label { Text = "日", AutoSize = true, Margin = new Padding(0, 4, 0, 0) });
        row.Controls.Add(_numDay);
        row.Controls.Add(_btnGenerate);

        group.Controls.Add(row);
        return group;
    }

    private Control BuildPresetPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

        var sectionHeader = CreateHeader("常用表达式（双击填入左侧）");
        sectionHeader.Dock = DockStyle.Top;

        var columnHeader = BuildPresetColumnHeader();
        columnHeader.Dock = DockStyle.Top;

        var listHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 4, 10, 10), BackColor = Color.White };
        listHost.Controls.Add(_lstPresets);

        panel.Controls.Add(listHost);
        panel.Controls.Add(columnHeader);
        panel.Controls.Add(sectionHeader);
        return panel;
    }

    private static Control BuildPresetColumnHeader()
    {
        var host = new Panel
        {
            Dock = DockStyle.Top,
            Height = PresetHeaderHeight + 1,
            BackColor = UiTheme.PanelBackColor,
            Padding = new Padding(10, 0, 10, 0),
        };

        var columns = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiTheme.PanelBackColor,
        };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));

        columns.Controls.Add(new Label
        {
            Text = "名称",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = UiTheme.MutedTextColor,
            Font = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Bold),
        }, 0, 0);
        columns.Controls.Add(new Label
        {
            Text = "表达式",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = UiTheme.MutedTextColor,
            // 表头文字为中文，统一使用微软雅黑，避免 Consolas 缺少中文字形回退导致字号观感不一致。
            Font = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Bold),
        }, 1, 0);

        host.Controls.Add(columns);
        host.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UiTheme.BorderColor });
        return host;
    }

    private static Label CreateHeader(string text) => new Label
    {
        Text = text,
        Dock = DockStyle.Top,
        Height = HeaderHeight,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(10, 0, 0, 0),
        BackColor = PanelBackColor,
        ForeColor = SystemColors.GrayText,
    };

    private CronMode CurrentMode => _rbLinux.Checked ? CronMode.Linux : CronMode.Quartz;

    private void OnModeChanged(object? sender, EventArgs e)
    {
        if (sender is RadioButton radio && !radio.Checked)
        {
            return;
        }

        var isQuartz = _rbQuartz.Checked;
        if (string.IsNullOrWhiteSpace(_txtCron.Text) ||
            _txtCron.Text == (isQuartz ? LinuxDefaultExpression : QuartzDefaultExpression))
        {
            _txtCron.Text = isQuartz ? QuartzDefaultExpression : LinuxDefaultExpression;
        }

        ReloadPresets();
        OnCalculate(null, EventArgs.Empty);
    }

    private void ReloadPresets()
    {
        _lstPresets.BeginUpdate();
        try
        {
            _lstPresets.Items.Clear();
            foreach (var preset in CronPresetCatalog.GetPresets(CurrentMode))
            {
                _lstPresets.Items.Add(preset);
            }
        }
        finally
        {
            _lstPresets.EndUpdate();
        }
    }

    private void UpdateGeneratorState()
    {
        var frequency = SelectedFrequency;
        _numMinute.Enabled = frequency != CronFrequency.EveryMinute;
        _numHour.Enabled = frequency == CronFrequency.EveryDay
            || frequency == CronFrequency.EveryWeek
            || frequency == CronFrequency.EveryMonth;
        _cboWeekday.Enabled = frequency == CronFrequency.EveryWeek;
        _numDay.Enabled = frequency == CronFrequency.EveryMonth;
    }

    private CronFrequency SelectedFrequency =>
        _cboFrequency.SelectedItem is FrequencyOption option ? option.Value : CronFrequency.EveryDay;

    private void OnGenerate(object? sender, EventArgs e)
    {
        var weekday = _cboWeekday.SelectedIndex + 1;
        if (!CronExpressionBuilder.TryBuild(
            CurrentMode,
            SelectedFrequency,
            (int)_numHour.Value,
            (int)_numMinute.Value,
            weekday,
            (int)_numDay.Value,
            out var expression,
            out var error))
        {
            ShowError("生成失败：" + error);
            return;
        }

        _txtCron.Text = expression;
        OnCalculate(null, EventArgs.Empty);
    }

    private void OnPresetActivated(object? sender, EventArgs e)
    {
        if (_lstPresets.SelectedItem is not CronPreset preset)
        {
            return;
        }

        _txtCron.Text = preset.Expression;
        OnCalculate(null, EventArgs.Empty);
    }

    private void OnCalculate(object? sender, EventArgs e)
    {
        var result = CronExpression.Parse(_txtCron.Text, CurrentMode);
        if (!result.Success || result.Expression is null)
        {
            ShowError("表达式不合法：" + result.Error);
            return;
        }

        var now = DateTime.Now;
        var times = result.Expression.GetNextOccurrences(now, ResultCount);
        if (times.Count == 0)
        {
            ShowError("表达式不合法：未来 20 年内没有可执行时间。");
            return;
        }

        _lstResults.BeginUpdate();
        try
        {
            _lstResults.Items.Clear();
            foreach (var time in times)
            {
                _lstResults.Items.Add(time.ToString("yyyy-MM-dd HH:mm:ss"));
            }
        }
        finally
        {
            _lstResults.EndUpdate();
        }

        SetStatus(
            "已计算 " + times.Count + " 次执行时间（基准时间 " + now.ToString("yyyy-MM-dd HH:mm:ss") + "）。",
            SystemColors.GrayText);
    }

    private void ShowError(string message)
    {
        _lstResults.Items.Clear();
        SetStatus(message, Color.Firebrick);
    }

    private void SetStatus(string message, Color color)
    {
        _lblStatus.Text = message;
        _lblStatus.ForeColor = color;
    }

    /// <summary>频率下拉项（显示中文名称）。</summary>
    private sealed class FrequencyOption
    {
        public FrequencyOption(CronFrequency value)
        {
            Value = value;
        }

        public CronFrequency Value { get; }

        public override string ToString()
        {
            switch (Value)
            {
                case CronFrequency.EveryMinute:
                    return "每分钟";
                case CronFrequency.EveryHour:
                    return "每小时";
                case CronFrequency.EveryDay:
                    return "每天";
                case CronFrequency.EveryWeek:
                    return "每周";
                case CronFrequency.EveryMonth:
                    return "每月";
                default:
                    return Value.ToString();
            }
        }
    }
}
