using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using DevTools.Services;

namespace DevTools.Tools;

/// <summary>JSON 段复制结果。</summary>
public sealed class JsonCopyEventArgs : EventArgs
{
    public JsonCopyEventArgs(bool success, string message)
    {
        Success = success;
        Message = message;
    }

    public bool Success { get; }

    public string Message { get; }
}

/// <summary>
/// 可折叠的 JSON 展示控件：单击选中字段名或字段值，Ctrl+C 或双击复制选中段。
/// </summary>
public sealed class JsonTreeView : ScrollableControl
{
    private const int RowHeight = 24;
    private const int IndentWidth = 16;
    private const int ExpanderWidth = 14;
    private const int ExpanderSize = 8;
    private const int LeftPadding = 8;
    private const int TopPadding = 4;
    private const int SelectionPadding = 2;
    private const int AutoExpandDepth = 2;

    private static readonly Color NameColor = Color.FromArgb(4, 81, 165);
    private static readonly Color StringColor = Color.FromArgb(163, 21, 21);
    private static readonly Color NumberColor = Color.FromArgb(9, 134, 88);
    private static readonly Color KeywordColor = Color.FromArgb(0, 0, 255);
    private static readonly Color NullColor = Color.FromArgb(128, 128, 128);
    private static readonly Color ContainerColor = Color.FromArgb(80, 80, 80);
    private static readonly Color SelectionBackColor = Color.FromArgb(204, 226, 255);
    private static readonly Color ExpanderColor = Color.FromArgb(110, 118, 130);

    private readonly List<Row> _rows = new List<Row>(64);
    private readonly HashSet<JsonNode> _collapsed = new HashSet<JsonNode>();

    private JsonNode? _root;
    private Row? _selectedRow;
    private Segment _selectedSegment = Segment.None;

    public JsonTreeView()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable,
            true);

        AutoScroll = true;
        TabStop = true;
        BackColor = Color.White;
        Font = new Font("Consolas", 9F);
    }

    /// <summary>复制字段名或字段值后触发，用于页面提示。</summary>
    public event EventHandler<JsonCopyEventArgs>? CopyFeedback;

    /// <summary>加载 JSON 根节点并默认展开前两层。</summary>
    public void SetJson(JsonNode? root)
    {
        _root = root;
        _collapsed.Clear();
        _selectedRow = null;
        _selectedSegment = Segment.None;

        if (_root is not null)
        {
            CollapseContainers(_root, 0, AutoExpandDepth);
        }

        RebuildRows();
    }

    /// <summary>清空展示内容。</summary>
    public void Clear()
    {
        _root = null;
        _collapsed.Clear();
        _rows.Clear();
        _selectedRow = null;
        _selectedSegment = Segment.None;
        AutoScrollMinSize = Size.Empty;
        Invalidate();
    }

    /// <summary>展开全部节点。</summary>
    public void ExpandAll()
    {
        _collapsed.Clear();
        RebuildRows();
    }

    /// <summary>折叠全部节点（保留根节点展开）。</summary>
    public void CollapseAll()
    {
        if (_root is null)
        {
            return;
        }

        _collapsed.Clear();
        CollapseContainers(_root, 0, 1);
        RebuildRows();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var offsetX = AutoScrollPosition.X;
        var offsetY = AutoScrollPosition.Y;

        foreach (var row in _rows)
        {
            var rowRect = Offset(row.Bounds, offsetX, offsetY);
            if (rowRect.Bottom < 0 || rowRect.Top > ClientSize.Height)
            {
                continue;
            }

            if (row.HasChildren)
            {
                DrawExpander(e.Graphics, row, offsetX, offsetY);
            }

            if (ReferenceEquals(row, _selectedRow) && _selectedSegment == Segment.Name)
            {
                FillSelection(e.Graphics, row.NameRect, offsetX, offsetY);
            }

            if (ReferenceEquals(row, _selectedRow) && _selectedSegment == Segment.Value)
            {
                FillSelection(e.Graphics, row.ValueRect, offsetX, offsetY);
            }

            if (row.NameText.Length > 0)
            {
                DrawText(e.Graphics, row.NameText, row.NameRect, NameColor, offsetX, offsetY);
            }

            if (row.ValueText.Length > 0)
            {
                DrawText(e.Graphics, row.ValueText, row.ValueRect, row.ValueColor, offsetX, offsetY);
            }
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.C))
        {
            CopySelection();
            return true;
        }

        if (keyData == Keys.Down)
        {
            MoveSelection(1);
            return true;
        }

        if (keyData == Keys.Up)
        {
            MoveSelection(-1);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();

        if (!TryHit(e.Location, out var row, out var segment) || row is null)
        {
            ClearSelection();
            return;
        }

        if (segment == Segment.Expander)
        {
            ToggleExpand(row);
            return;
        }

        if (segment == Segment.None)
        {
            ClearSelection();
            return;
        }

        _selectedRow = row;
        _selectedSegment = segment;
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);

        if (!TryHit(e.Location, out var row, out var segment) || row is null)
        {
            return;
        }

        if (segment != Segment.Name && segment != Segment.Value)
        {
            return;
        }

        _selectedRow = row;
        _selectedSegment = segment;
        Invalidate();
        CopyToClipboard(row, segment);
    }

    private void CopySelection()
    {
        if (_selectedRow is null || _selectedSegment == Segment.None || _selectedSegment == Segment.Expander)
        {
            CopyFeedback?.Invoke(this, new JsonCopyEventArgs(false, "请先单击选中字段名或字段值"));
            return;
        }

        CopyToClipboard(_selectedRow, _selectedSegment);
    }

    private void CopyToClipboard(Row row, Segment segment)
    {
        var text = segment == Segment.Name ? row.CopyName : BuildCopyValue(row.Node);
        try
        {
            Clipboard.SetText(text);
            var label = segment == Segment.Name ? "字段名" : "字段值";
            CopyFeedback?.Invoke(this, new JsonCopyEventArgs(true, "已复制" + label + "：" + Shorten(text, 40)));
        }
        catch (ExternalException ex)
        {
            CopyFeedback?.Invoke(this, new JsonCopyEventArgs(false, "复制失败：" + ex.Message));
        }
        catch (ThreadStateException ex)
        {
            CopyFeedback?.Invoke(this, new JsonCopyEventArgs(false, "复制失败：" + ex.Message));
        }
    }

    private static string BuildCopyValue(JsonNode node)
    {
        switch (node.Type)
        {
            case JsonNodeType.Object:
            case JsonNodeType.Array:
                return JsonFormatter.Format(node);
            case JsonNodeType.String:
                return node.Value ?? string.Empty;
            default:
                return node.Value ?? "null";
        }
    }

    private static string Shorten(string text, int maxLength)
    {
        var singleLine = text.Replace("\r", " ").Replace("\n", " ");
        return singleLine.Length <= maxLength ? singleLine : singleLine.Substring(0, maxLength) + "…";
    }

    private void MoveSelection(int delta)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        var index = _selectedRow is null ? -1 : _rows.IndexOf(_selectedRow);
        var target = index < 0 ? 0 : Math.Min(_rows.Count - 1, Math.Max(0, index + delta));
        _selectedRow = _rows[target];
        if (_selectedSegment == Segment.None)
        {
            _selectedSegment = Segment.Name;
        }

        ScrollControlIntoView(_selectedRow, target);
        Invalidate();
    }

    private void ScrollControlIntoView(Row row, int index)
    {
        var top = index * RowHeight;
        var viewTop = -AutoScrollPosition.Y;
        var viewBottom = viewTop + ClientSize.Height;

        if (top < viewTop)
        {
            AutoScrollPosition = new Point(0, top);
        }
        else if (top + RowHeight > viewBottom)
        {
            AutoScrollPosition = new Point(0, top + RowHeight - ClientSize.Height);
        }
    }

    private void ClearSelection()
    {
        if (_selectedRow is null && _selectedSegment == Segment.None)
        {
            return;
        }

        _selectedRow = null;
        _selectedSegment = Segment.None;
        Invalidate();
    }

    private void ToggleExpand(Row row)
    {
        if (!row.HasChildren)
        {
            return;
        }

        if (!_collapsed.Remove(row.Node))
        {
            _collapsed.Add(row.Node);
        }

        RebuildRows();
    }

    private bool TryHit(Point location, out Row? row, out Segment segment)
    {
        var contentPoint = new Point(location.X - AutoScrollPosition.X, location.Y - AutoScrollPosition.Y);
        foreach (var candidate in _rows)
        {
            if (contentPoint.Y < candidate.Bounds.Top || contentPoint.Y >= candidate.Bounds.Bottom)
            {
                continue;
            }

            row = candidate;
            if (candidate.HasChildren && candidate.ExpanderRect.Contains(contentPoint))
            {
                segment = Segment.Expander;
                return true;
            }

            if (candidate.NameRect.Contains(contentPoint))
            {
                segment = Segment.Name;
                return true;
            }

            if (candidate.ValueRect.Contains(contentPoint))
            {
                segment = Segment.Value;
                return true;
            }

            segment = Segment.None;
            return true;
        }

        row = null;
        segment = Segment.None;
        return false;
    }

    private void RebuildRows()
    {
        var selectedNode = _selectedRow?.Node;
        var selectedSegment = _selectedSegment;

        _rows.Clear();
        if (_root is not null)
        {
            AddRow(_root, 0, string.Empty, string.Empty);
        }

        var contentWidth = 0;
        foreach (var row in _rows)
        {
            contentWidth = Math.Max(contentWidth, row.Bounds.Right);
        }

        AutoScrollMinSize = new Size(contentWidth + LeftPadding, _rows.Count * RowHeight + TopPadding * 2);

        _selectedRow = null;
        _selectedSegment = Segment.None;
        if (selectedNode is not null)
        {
            var restored = _rows.Find(item => ReferenceEquals(item.Node, selectedNode));
            if (restored is not null)
            {
                _selectedRow = restored;
                _selectedSegment = selectedSegment;
            }
        }

        Invalidate();
    }

    private void AddRow(JsonNode node, int depth, string nameText, string copyName)
    {
        var y = TopPadding + _rows.Count * RowHeight;
        var x = LeftPadding + depth * IndentWidth;
        var hasChildren = node.HasChildren;
        var expanded = hasChildren && !_collapsed.Contains(node);

        var row = new Row(node, hasChildren)
        {
            NameText = nameText,
            CopyName = copyName,
            ValueText = BuildValueText(node),
            ValueColor = GetValueColor(node.Type),
            IsExpanded = expanded,
        };

        if (hasChildren)
        {
            row.ExpanderRect = new Rectangle(x, y + (RowHeight - ExpanderSize) / 2, ExpanderSize, ExpanderSize);
        }

        x += ExpanderWidth;

        if (nameText.Length > 0)
        {
            var nameWidth = Measure(nameText);
            row.NameRect = new Rectangle(x, y, nameWidth, RowHeight);
            x += nameWidth;
        }
        else
        {
            row.NameRect = new Rectangle(x, y, 0, RowHeight);
        }

        var valueWidth = row.ValueText.Length == 0 ? 1 : Measure(row.ValueText);
        row.ValueRect = new Rectangle(x, y, valueWidth, RowHeight);
        row.Bounds = new Rectangle(0, y, row.ValueRect.Right, RowHeight);

        _rows.Add(row);

        if (!expanded)
        {
            return;
        }

        for (var i = 0; i < node.Children.Count; i++)
        {
            var child = node.Children[i];
            var isProperty = child.Name is not null;
            var displayName = isProperty ? "\"" + child.Name + "\":" : "[" + i + "]:";
            var childCopyName = isProperty ? child.Name! : "[" + i + "]";
            AddRow(child, depth + 1, displayName, childCopyName);
        }
    }

    private static string BuildValueText(JsonNode node)
    {
        switch (node.Type)
        {
            case JsonNodeType.Object:
                return "{ } 共 " + node.Children.Count + " 个属性";
            case JsonNodeType.Array:
                return "[ ] 共 " + node.Children.Count + " 个元素";
            case JsonNodeType.String:
                return "\"" + EscapeForDisplay(node.Value ?? string.Empty) + "\"";
            default:
                return node.Value ?? "null";
        }
    }

    private static string EscapeForDisplay(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length + 8);
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    builder.Append(ch);
                    break;
            }
        }

        return builder.ToString();
    }

    private static Color GetValueColor(JsonNodeType type)
    {
        switch (type)
        {
            case JsonNodeType.String:
                return StringColor;
            case JsonNodeType.Number:
                return NumberColor;
            case JsonNodeType.Boolean:
                return KeywordColor;
            case JsonNodeType.Null:
                return NullColor;
            default:
                return ContainerColor;
        }
    }

    private void CollapseContainers(JsonNode node, int depth, int minDepth)
    {
        if (depth >= minDepth && node.HasChildren)
        {
            _collapsed.Add(node);
        }

        foreach (var child in node.Children)
        {
            CollapseContainers(child, depth + 1, minDepth);
        }
    }

    private void DrawExpander(Graphics graphics, Row row, int offsetX, int offsetY)
    {
        var rect = Offset(row.ExpanderRect, offsetX, offsetY);
        var points = row.IsExpanded
            ? new[]
            {
                new Point(rect.Left, rect.Top),
                new Point(rect.Right, rect.Top),
                new Point(rect.Left + rect.Width / 2, rect.Bottom),
            }
            : new[]
            {
                new Point(rect.Left, rect.Top),
                new Point(rect.Left, rect.Bottom),
                new Point(rect.Right, rect.Top + rect.Height / 2),
            };

        using var brush = new SolidBrush(ExpanderColor);
        graphics.FillPolygon(brush, points);
    }

    private void FillSelection(Graphics graphics, Rectangle rect, int offsetX, int offsetY)
    {
        var target = Offset(rect, offsetX, offsetY);
        target.Inflate(SelectionPadding, 0);
        using var brush = new SolidBrush(SelectionBackColor);
        graphics.FillRectangle(brush, target);
    }

    private void DrawText(Graphics graphics, string text, Rectangle rect, Color color, int offsetX, int offsetY)
    {
        var target = Offset(rect, offsetX, offsetY);
        TextRenderer.DrawText(
            graphics,
            text,
            Font,
            target,
            color,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    private static Rectangle Offset(Rectangle rect, int offsetX, int offsetY) =>
        new Rectangle(rect.X + offsetX, rect.Y + offsetY, rect.Width, rect.Height);

    private int Measure(string text) =>
        TextRenderer.MeasureText(
            text,
            Font,
            new Size(int.MaxValue, RowHeight),
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

    /// <summary>展示行：节点、文本与命中区域。</summary>
    private sealed class Row
    {
        public Row(JsonNode node, bool hasChildren)
        {
            Node = node;
            HasChildren = hasChildren;
        }

        public JsonNode Node { get; }

        public bool HasChildren { get; }

        public bool IsExpanded { get; set; }

        public string NameText { get; set; } = string.Empty;

        public string CopyName { get; set; } = string.Empty;

        public string ValueText { get; set; } = string.Empty;

        public Color ValueColor { get; set; } = Color.Black;

        public Rectangle Bounds { get; set; }

        public Rectangle NameRect { get; set; }

        public Rectangle ValueRect { get; set; }

        public Rectangle ExpanderRect { get; set; }
    }

    /// <summary>命中区域类型。</summary>
    private enum Segment
    {
        None,
        Expander,
        Name,
        Value,
    }
}
