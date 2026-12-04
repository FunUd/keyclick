using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace KeyClick.App.Overlay;

/// <summary>
/// High-speed DrawingContext renderer for KeyClick hint badges and status banner.
/// </summary>
public sealed class OverlayRenderer : FrameworkElement
{
    private static readonly Typeface HintTypeface = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface DebugTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private static readonly Brush ActiveBgBrush = CreateFrozenBrush(Color.FromArgb(235, 22, 24, 30));
    private static readonly Brush DimmedBgBrush = CreateFrozenBrush(Color.FromArgb(65, 22, 24, 30));
    private static readonly Brush MatchedPrefixBrush = CreateFrozenBrush(Color.FromRgb(255, 208, 64));
    private static readonly Brush RemainingCharBrush = CreateFrozenBrush(Color.FromRgb(245, 247, 250));
    private static readonly Brush DimmedTextBrush = CreateFrozenBrush(Color.FromArgb(95, 200, 205, 215));
    private static readonly Brush DebugSuffixBrush = CreateFrozenBrush(Color.FromRgb(148, 197, 255));
    private static readonly Brush BannerBgBrush = CreateFrozenBrush(Color.FromArgb(230, 18, 20, 26));
    private static readonly Brush BannerErrorBgBrush = CreateFrozenBrush(Color.FromArgb(235, 130, 24, 24));

    private static readonly Pen ActiveBorderPen = CreateFrozenPen(Color.FromRgb(255, 196, 46), 1.25);
    private static readonly Pen DefaultBorderPen = CreateFrozenPen(Color.FromRgb(94, 156, 255), 1.0);
    private static readonly Pen DimmedBorderPen = CreateFrozenPen(Color.FromArgb(60, 120, 130, 150), 0.75);
    private static readonly Pen BannerBorderPen = CreateFrozenPen(Color.FromRgb(94, 156, 255), 1.2);

    private IReadOnlyList<PositionedHintBadge> _badges = [];
    private string _typedPrefix = string.Empty;
    private bool _isErrorFlash;
    private string? _statusText;

    public void UpdateState(
        IReadOnlyList<PositionedHintBadge> badges,
        string typedPrefix,
        bool isErrorFlash,
        string? statusText = null)
    {
        _badges = badges;
        _typedPrefix = typedPrefix;
        _isErrorFlash = isErrorFlash;
        _statusText = statusText;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double dpiScale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        bool hasPrefix = _typedPrefix.Length > 0;

        foreach (PositionedHintBadge badge in _badges)
        {
            string label = badge.Assignment.Label;
            bool isMatch = !hasPrefix || label.StartsWith(_typedPrefix, StringComparison.Ordinal);

            if (!isMatch)
            {
                DrawDimmedBadge(dc, badge, dpiScale);
            }
        }

        // Draw matching badges last so they always appear on top of dimmed badges.
        foreach (PositionedHintBadge badge in _badges)
        {
            string label = badge.Assignment.Label;
            bool isMatch = !hasPrefix || label.StartsWith(_typedPrefix, StringComparison.Ordinal);

            if (isMatch)
            {
                DrawActiveBadge(dc, badge, hasPrefix, dpiScale);
            }
        }

        if (hasPrefix || _isErrorFlash || !string.IsNullOrEmpty(_statusText))
        {
            DrawTopBanner(dc, dpiScale);
        }
    }

    private void DrawActiveBadge(DrawingContext dc, PositionedHintBadge badge, bool hasPrefix, double pixelsPerDip)
    {
        Rect rect = new(badge.Left, badge.Top, badge.Width, badge.Height);
        Pen border = hasPrefix ? ActiveBorderPen : DefaultBorderPen;
        dc.DrawRoundedRectangle(ActiveBgBrush, border, rect, 4.0, 4.0);

        string label = badge.Assignment.Label;
        double textX = badge.Left + 5.0;
        double textY = badge.Top + 2.0;

        if (_typedPrefix.Length > 0 && label.StartsWith(_typedPrefix, StringComparison.Ordinal))
        {
            FormattedText prefixFt = CreateFormattedText(_typedPrefix, HintTypeface, 12.5, MatchedPrefixBrush, pixelsPerDip);
            dc.DrawText(prefixFt, new Point(textX, textY));
            textX += prefixFt.WidthIncludingTrailingWhitespace;

            string remainder = label[_typedPrefix.Length..];
            if (remainder.Length > 0)
            {
                FormattedText remFt = CreateFormattedText(remainder, HintTypeface, 12.5, RemainingCharBrush, pixelsPerDip);
                dc.DrawText(remFt, new Point(textX, textY));
                textX += remFt.WidthIncludingTrailingWhitespace;
            }
        }
        else
        {
            FormattedText labelFt = CreateFormattedText(label, HintTypeface, 12.5, RemainingCharBrush, pixelsPerDip);
            dc.DrawText(labelFt, new Point(textX, textY));
            textX += labelFt.WidthIncludingTrailingWhitespace;
        }

        if (badge.DisplayText.Length > label.Length)
        {
            string suffix = badge.DisplayText[label.Length..];
            FormattedText debugFt = CreateFormattedText(suffix, DebugTypeface, 10.0, DebugSuffixBrush, pixelsPerDip);
            dc.DrawText(debugFt, new Point(textX + 2.0, textY + 1.5));
        }
    }

    private static void DrawDimmedBadge(DrawingContext dc, PositionedHintBadge badge, double pixelsPerDip)
    {
        Rect rect = new(badge.Left, badge.Top, badge.Width, badge.Height);
        dc.DrawRoundedRectangle(DimmedBgBrush, DimmedBorderPen, rect, 4.0, 4.0);

        FormattedText labelFt = CreateFormattedText(badge.Assignment.Label, HintTypeface, 12.0, DimmedTextBrush, pixelsPerDip);
        dc.DrawText(labelFt, new Point(badge.Left + 5.0, badge.Top + 2.0));
    }

    private void DrawTopBanner(DrawingContext dc, double pixelsPerDip)
    {
        string text = _isErrorFlash
            ? "No matching hint"
            : (!string.IsNullOrEmpty(_statusText)
                ? (_typedPrefix.Length == 0 ? _statusText : $"{_statusText} | {_typedPrefix}")
                : $"KeyClick: {_typedPrefix}");

        FormattedText ft = CreateFormattedText(text, DebugTypeface, 13.0, RemainingCharBrush, pixelsPerDip);
        double width = ft.Width + 24.0;
        double height = ft.Height + 10.0;
        double left = Math.Max(8.0, (ActualWidth - width) / 2.0);
        double top = 8.0;

        Brush bg = _isErrorFlash ? BannerErrorBgBrush : BannerBgBrush;
        dc.DrawRoundedRectangle(bg, BannerBorderPen, new Rect(left, top, width, height), 6.0, 6.0);
        dc.DrawText(ft, new Point(left + 12.0, top + 5.0));
    }

    private static FormattedText CreateFormattedText(
        string text,
        Typeface typeface,
        double size,
        Brush brush,
        double pixelsPerDip) =>
        new(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            size,
            brush,
            pixelsPerDip);

    private static Brush CreateFrozenBrush(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }

    private static Pen CreateFrozenPen(Color color, double thickness)
    {
        Pen pen = new(CreateFrozenBrush(color), thickness);
        pen.Freeze();
        return pen;
    }
}
