using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DevTools.Data;
using DevTools.Services;

namespace DevTools.Tools;

/// <summary>号码生成器：身份证、手机号、统一社会信用代码、邮箱四个区块并排，各生成 10 条号码。</summary>
public sealed class NumberGeneratorPage : UserControl, IToolPage
{
    private const int NumbersPerBlock = 10;
    private const int BlockCount = 3;
    private const int OptionRowHeight = 26;
    private const int DefaultMinAge = 18;
    private const int DefaultMaxAge = 60;
    private const int MaxAgeValue = 120;
    private const int SmallInputWidth = 52;
    private const int DateInputWidth = 100;

    private readonly RadioButton _rbAgeRange = new RadioButton
    {
        Text = "年龄范围",
        AutoSize = true,
        Checked = true,
        Margin = new Padding(0, 0, 6, 0),
    };

    private readonly RadioButton _rbBirthDate = new RadioButton
    {
        Text = "出生日期",
        AutoSize = true,
        Margin = new Padding(0, 0, 6, 0),
    };

    private readonly NumericUpDown _numMinAge = new NumericUpDown
    {
        Minimum = 0,
        Maximum = MaxAgeValue,
        Value = DefaultMinAge,
        Width = SmallInputWidth,
        Margin = new Padding(0, 0, 2, 0),
    };

    private readonly NumericUpDown _numMaxAge = new NumericUpDown
    {
        Minimum = 0,
        Maximum = MaxAgeValue,
        Value = DefaultMaxAge,
        Width = SmallInputWidth,
        Margin = new Padding(0, 0, 0, 0),
    };

    private readonly DateTimePicker _dtBirthFrom = new DateTimePicker
    {
        Format = DateTimePickerFormat.Short,
        Width = DateInputWidth,
        Value = DateTime.Today.AddYears(-DefaultMaxAge),
        Margin = new Padding(0, 0, 2, 0),
    };

    private readonly DateTimePicker _dtBirthTo = new DateTimePicker
    {
        Format = DateTimePickerFormat.Short,
        Width = DateInputWidth,
        Value = DateTime.Today.AddYears(-DefaultMinAge),
        Margin = new Padding(0, 0, 0, 0),
    };

    private readonly RadioButton _rbMale = new RadioButton
    {
        Text = "男",
        AutoSize = true,
        Checked = true,
        Margin = new Padding(0, 0, 8, 0),
    };

    private readonly RadioButton _rbFemale = new RadioButton
    {
        Text = "女",
        AutoSize = true,
        Margin = new Padding(0, 0, 0, 0),
    };

    private readonly ComboBox _cboProvince = new ComboBox
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        Margin = new Padding(0),
    };

    private readonly TableLayoutPanel _agePanel = new TableLayoutPanel
    {
        Dock = DockStyle.Fill,
        Margin = new Padding(0),
    };

    private readonly List<NumberBlock> _blocks = new List<NumberBlock>();

    private readonly TableLayoutPanel _datePanel = new TableLayoutPanel
    {
        Dock = DockStyle.Fill,
        Margin = new Padding(0),
    };

    public NumberGeneratorPage()
    {
        SuspendLayout();

        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 8.25F);
        DoubleBuffered = true;

        foreach (var province in ProvinceCatalog.All)
        {
            _cboProvince.Items.Add(province);
        }

        _cboProvince.Items.Insert(0, "随机（不限）");
        _cboProvince.SelectedIndex = 0;

        _rbAgeRange.CheckedChanged += (_, _) => UpdateIdCardOptionState();
        _rbBirthDate.CheckedChanged += (_, _) => UpdateIdCardOptionState();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(BuildHintBar(), 0, 0);
        root.Controls.Add(BuildBlocks(), 0, 1);
        Controls.Add(root);

        UpdateIdCardOptionState();
        ResumeLayout(false);
    }

    public string Title => "号码生成器";

    private Control BuildHintBar()
    {
        var bar = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(16, 4, 16, 0),
            Margin = new Padding(0),
        };

        var hint = new Label
        {
            Text = "点击任意号码即可复制到剪贴板。",
            Dock = DockStyle.Left,
            AutoSize = false,
            Width = 320,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = SystemColors.GrayText,
            Font = new Font("Microsoft YaHei UI", 10F),
        };

        var regenerateAll = new OutlineButton
        {
            Text = "全部重新生成",
            Dock = DockStyle.Right,
            Width = 118,
            BorderWidth = 2,
            Font = new Font("Microsoft YaHei UI", 9F),
        };
        regenerateAll.Click += (_, _) => RegenerateAll();

        bar.Controls.Add(hint);
        bar.Controls.Add(regenerateAll);
        return bar;
    }

    /// <summary>依次触发三个区块的重新生成。</summary>
    private void RegenerateAll()
    {
        foreach (var block in _blocks)
        {
            block.Regenerate();
        }
    }

    private Control BuildBlocks()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = BlockCount,
            RowCount = 1,
            Padding = new Padding(10, 0, 10, 10),
            BackColor = Color.White,
        };

        for (var i = 0; i < BlockCount; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / BlockCount));
        }

        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var idCardBlock = new NumberBlock("身份证号码", GenerateIdCards, ShowCopyFeedback);
        idCardBlock.SetOptions(BuildIdCardOptions());
        _blocks.Add(idCardBlock);
        grid.Controls.Add(idCardBlock, 0, 0);

        var phoneBlock = new NumberBlock("手机号码", GeneratePhoneNumbers, ShowCopyFeedback);
        _blocks.Add(phoneBlock);
        grid.Controls.Add(phoneBlock, 1, 0);

        var creditBlock = new NumberBlock("统一社会信用代码", GenerateCreditCodes, ShowCopyFeedback);
        _blocks.Add(creditBlock);
        grid.Controls.Add(creditBlock, 2, 0);

        return grid;
    }

    private Control BuildIdCardOptions()
    {
        // 固定尺寸布局：避免 AutoSize 容器反复测量，显著降低首次布局耗时。
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            AutoSize = false,
            Height = OptionRowHeight * 4,
            Margin = new Padding(0),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 4; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, OptionRowHeight));
        }

        // 模式行：两个单选同容器，依靠 WinForms 自动互斥。
        var modeRow = CreateOptionRow(null, _rbAgeRange, _rbBirthDate);

        // 条件行：按模式只显示其一；标题与控件在行内垂直居中。
        FillOptionRow(
            _agePanel,
            "年龄",
            _numMinAge,
            new Label { Text = "~", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(2, 0, 2, 0) },
            _numMaxAge);

        FillOptionRow(
            _datePanel,
            "生日",
            _dtBirthFrom,
            new Label { Text = "~", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(2, 0, 2, 0) },
            _dtBirthTo);

        var conditionHost = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        conditionHost.Controls.Add(_datePanel);
        conditionHost.Controls.Add(_agePanel);

        var genderRow = CreateOptionRow("性别", _rbMale, _rbFemale);

        layout.Controls.Add(modeRow, 0, 0);
        layout.Controls.Add(conditionHost, 0, 1);
        layout.Controls.Add(genderRow, 0, 2);
        layout.Controls.Add(_cboProvince, 0, 3);

        return layout;
    }

    /// <summary>新建一行「标题 + 控件」，各控件与标题在行内垂直居中。</summary>
    private static TableLayoutPanel CreateOptionRow(string? caption, params Control[] controls)
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        FillOptionRow(row, caption, controls);
        return row;
    }

    /// <summary>把「标题 + 控件」填入表格行：标题列自适应，最后一列占剩余宽度，全部垂直居中。</summary>
    private static void FillOptionRow(TableLayoutPanel row, string? caption, params Control[] controls)
    {
        row.SuspendLayout();
        row.Controls.Clear();
        row.ColumnStyles.Clear();
        row.RowStyles.Clear();

        var captionColumns = caption is null ? 0 : 1;
        row.ColumnCount = captionColumns + controls.Length;
        row.RowCount = 1;
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var column = 0;
        if (caption is not null)
        {
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.Controls.Add(
                new Label
                {
                    Text = caption,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0, 0, 6, 0),
                },
                column++,
                0);
        }

        for (var i = 0; i < controls.Length; i++)
        {
            var isLast = i == controls.Length - 1;
            row.ColumnStyles.Add(isLast
                ? new ColumnStyle(SizeType.Percent, 100)
                : new ColumnStyle(SizeType.AutoSize));

            var control = controls[i];
            control.Anchor = AnchorStyles.Left;
            row.Controls.Add(control, column++, 0);
        }

        row.ResumeLayout(false);
    }

    private void UpdateIdCardOptionState()
    {
        _agePanel.Visible = _rbAgeRange.Checked;
        _datePanel.Visible = _rbBirthDate.Checked;
    }

    private IReadOnlyList<string> GenerateIdCards()
    {
        var provinceCode = _cboProvince.SelectedItem is ProvinceOption province ? province.Code : null;

        DateTime birthFrom;
        DateTime birthTo;
        if (_rbAgeRange.Checked)
        {
            var (from, to) = IdCardGenerator.AgeRangeToBirthDates(
                (int)_numMinAge.Value,
                (int)_numMaxAge.Value,
                DateTime.Today);
            birthFrom = from;
            birthTo = to;
        }
        else
        {
            birthFrom = _dtBirthFrom.Value.Date;
            birthTo = _dtBirthTo.Value.Date;
        }

        var options = new IdCardOptions(birthFrom, birthTo, provinceCode, _rbMale.Checked);
        var numbers = new List<string>(NumbersPerBlock);
        for (var i = 0; i < NumbersPerBlock; i++)
        {
            numbers.Add(IdCardGenerator.Generate(options));
        }

        return numbers;
    }

    private static IReadOnlyList<string> GeneratePhoneNumbers()
    {
        var numbers = new List<string>(NumbersPerBlock);
        for (var i = 0; i < NumbersPerBlock; i++)
        {
            numbers.Add(PhoneNumberGenerator.Generate());
        }

        return numbers;
    }

    private static IReadOnlyList<string> GenerateCreditCodes()
    {
        var numbers = new List<string>(NumbersPerBlock);
        for (var i = 0; i < NumbersPerBlock; i++)
        {
            numbers.Add(CreditCodeGenerator.Generate());
        }

        return numbers;
    }

    private void ShowCopyFeedback(bool success, string message) =>
        ToastPresenter.Show(this, message, success);
}
