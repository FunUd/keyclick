namespace KeyClick.Contracts.Models;

/// <summary>
/// Represents an immutable rectangle in physical screen pixel coordinates.
/// Supports negative coordinates on monitors positioned left of or above the primary display.
/// </summary>
public readonly record struct ScreenRect(double Left, double Top, double Width, double Height)
{
    /// <summary>Gets the X coordinate of the right edge.</summary>
    public double Right => Left + Width;

    /// <summary>Gets the Y coordinate of the bottom edge.</summary>
    public double Bottom => Top + Height;

    /// <summary>Gets a value indicating whether this rectangle has finite, positive area.</summary>
    public bool IsValid =>
        double.IsFinite(Left) &&
        double.IsFinite(Top) &&
        double.IsFinite(Width) &&
        double.IsFinite(Height) &&
        Width > 0 &&
        Height > 0;

    /// <summary>Determines whether this rectangle intersects with <paramref name="other"/>.</summary>
    public bool IntersectsWith(ScreenRect other)
    {
        if (!IsValid || !other.IsValid)
        {
            return false;
        }

        return Left < other.Right &&
               Right > other.Left &&
               Top < other.Bottom &&
               Bottom > other.Top;
    }

    /// <summary>Returns the intersecting rectangle, or an empty rect if there is no overlap.</summary>
    public ScreenRect Intersect(ScreenRect other)
    {
        if (!IntersectsWith(other))
        {
            return default;
        }

        double left = Math.Max(Left, other.Left);
        double top = Math.Max(Top, other.Top);
        double right = Math.Min(Right, other.Right);
        double bottom = Math.Min(Bottom, other.Bottom);

        return new ScreenRect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }
}
