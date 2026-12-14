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
        Margin = new Padding(0, 2, 6, 0),
    };

    private readonly RadioButton _rbBirthDate = new RadioButton
    {
        Text = "出生日期",
        AutoSize = true,
        Margin = new Padding(0, 2, 6, 0),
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
        Margin = new Padding(0, 2, 8, 0),
    };

    private readonly RadioButton _rbFemale = new RadioButton
    {
        Text = "女",
        AutoSize = true,
        Margin = new Padding(0, 2, 0, 0),
    };

    private readonly ComboBox _cboProvince = new ComboBox
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Dock = DockStyle.Fill,
        Margin = new Padding(0),
    };

    private readonly FlowLayoutPanel _agePanel = new FlowLayoutPanel
    {
        WrapContents = false,
        Dock = DockStyle.Fill,
        Margin = new Padding(0),
    };

    private readonly FlowLayoutPanel _datePanel = new FlowLayoutPanel
    {
        WrapContents = false,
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
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.White,
            Padding = new Padding(16, 0, 0, 0),
            Margin = new Padding(0),
        };

        bar.Controls.Add(new Label
        {
            Text = "点击任意号码即可复制到剪贴板。",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Font = new Font("Microsoft YaHei UI", 10F),
            Margin = new Padding(0, 6, 0, 0),
        });

        return bar;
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
        grid.Controls.Add(idCardBlock, 0, 0);

        grid.Controls.Add(new NumberBlock("手机号码", GeneratePhoneNumbers, ShowCopyFeedback), 1, 0);
        grid.Controls.Add(new NumberBlock("统一社会信用代码", GenerateCreditCodes, ShowCopyFeedback), 2, 0);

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
        var modeRow = new FlowLayoutPanel
        {
            WrapContents = false,
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
        };
        modeRow.Controls.Add(_rbAgeRange);
        modeRow.Controls.Add(_rbBirthDate);

        // 条件行：按模式只显示其一，始终单行不换行。
        _agePanel.Controls.Add(new Label { Text = "年龄", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        _agePanel.Controls.Add(_numMinAge);
        _agePanel.Controls.Add(new Label { Text = "~", AutoSize = true, Margin = new Padding(2, 6, 2, 0) });
        _agePanel.Controls.Add(_numMaxAge);

        _datePanel.Controls.Add(new Label { Text = "生日", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        _datePanel.Controls.Add(_dtBirthFrom);
        _datePanel.Controls.Add(new Label { Text = "~", AutoSize = true, Margin = new Padding(2, 6, 2, 0) });
        _datePanel.Controls.Add(_dtBirthTo);

        var conditionHost = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        conditionHost.Controls.Add(_datePanel);
        conditionHost.Controls.Add(_agePanel);

        var genderRow = new FlowLayoutPanel
        {
            WrapContents = false,
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
        };
        genderRow.Controls.Add(new Label { Text = "性别", AutoSize = true, Margin = new Padding(0, 6, 6, 0) });
        genderRow.Controls.Add(_rbMale);
        genderRow.Controls.Add(_rbFemale);

        layout.Controls.Add(modeRow, 0, 0);
        layout.Controls.Add(conditionHost, 0, 1);
        layout.Controls.Add(genderRow, 0, 2);
        layout.Controls.Add(_cboProvince, 0, 3);

        return layout;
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
