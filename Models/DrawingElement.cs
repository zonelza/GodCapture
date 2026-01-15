using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using FontFamily = System.Windows.Media.FontFamily;
using Size = System.Windows.Size;
using FlowDirection = System.Windows.FlowDirection;
using Application = System.Windows.Application;

namespace ScreenCapture.Models;

public abstract class DrawingElement
{
    public Guid Id { get; } = Guid.NewGuid();
    public Color StrokeColor { get; set; } = Colors.Red;
    public double StrokeThickness { get; set; } = 2;
    public abstract void Draw(DrawingContext dc);
    public abstract Rect GetBounds();
    public abstract DrawingElement Clone();
}

public class LineElement : DrawingElement
{
    public Point StartPoint { get; set; }
    public Point EndPoint { get; set; }

    public override void Draw(DrawingContext dc)
    {
        var pen = new Pen(new SolidColorBrush(StrokeColor), StrokeThickness);
        pen.Freeze();
        dc.DrawLine(pen, StartPoint, EndPoint);
    }

    public override Rect GetBounds()
    {
        return new Rect(StartPoint, EndPoint);
    }

    public override DrawingElement Clone()
    {
        return new LineElement
        {
            StartPoint = StartPoint,
            EndPoint = EndPoint,
            StrokeColor = StrokeColor,
            StrokeThickness = StrokeThickness
        };
    }
}

public class ArrowElement : DrawingElement
{
    public Point StartPoint { get; set; }
    public Point EndPoint { get; set; }

    public override void Draw(DrawingContext dc)
    {
        var direction = EndPoint - StartPoint;
        if (direction.Length < double.Epsilon)
        {
            return;
        }

        direction.Normalize();

        var pen = new Pen(new SolidColorBrush(StrokeColor), StrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        pen.Freeze();

        var headLength = Math.Max(20, StrokeThickness * 6);
        headLength = Math.Min(headLength, (EndPoint - StartPoint).Length * 0.5);
        var headWidth = Math.Max(16, StrokeThickness * 4);
        var basePoint = EndPoint - direction * headLength;
        var perp = new Vector(-direction.Y, direction.X);
        perp.Normalize();
        var halfWidth = headWidth / 2;

        var leftPoint = basePoint + perp * halfWidth;
        var rightPoint = basePoint - perp * halfWidth;

        dc.DrawLine(pen, StartPoint, basePoint);

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(EndPoint, true, true);
            ctx.LineTo(leftPoint, true, true);
            ctx.LineTo(rightPoint, true, true);
        }
        geometry.Freeze();

        var brush = new SolidColorBrush(StrokeColor);
        brush.Freeze();
        dc.DrawGeometry(brush, null, geometry);
    }

    public override Rect GetBounds()
    {
        return new Rect(StartPoint, EndPoint);
    }

    public override DrawingElement Clone()
    {
        return new ArrowElement
        {
            StartPoint = StartPoint,
            EndPoint = EndPoint,
            StrokeColor = StrokeColor,
            StrokeThickness = StrokeThickness
        };
    }
}

public class RectangleElement : DrawingElement
{
    public Rect Bounds { get; set; }
    public Color? FillColor { get; set; }

    public override void Draw(DrawingContext dc)
    {
        var pen = new Pen(new SolidColorBrush(StrokeColor), StrokeThickness);
        pen.Freeze();
        
        Brush? fill = FillColor.HasValue ? new SolidColorBrush(FillColor.Value) : null;
        fill?.Freeze();
        
        dc.DrawRectangle(fill, pen, Bounds);
    }

    public override Rect GetBounds() => Bounds;

    public override DrawingElement Clone()
    {
        return new RectangleElement
        {
            Bounds = Bounds,
            StrokeColor = StrokeColor,
            StrokeThickness = StrokeThickness,
            FillColor = FillColor
        };
    }
}

public class EllipseElement : DrawingElement
{
    public Point Center { get; set; }
    public double RadiusX { get; set; }
    public double RadiusY { get; set; }
    public Color? FillColor { get; set; }

    public override void Draw(DrawingContext dc)
    {
        var pen = new Pen(new SolidColorBrush(StrokeColor), StrokeThickness);
        pen.Freeze();
        
        Brush? fill = FillColor.HasValue ? new SolidColorBrush(FillColor.Value) : null;
        fill?.Freeze();
        
        dc.DrawEllipse(fill, pen, Center, RadiusX, RadiusY);
    }

    public override Rect GetBounds()
    {
        return new Rect(Center.X - RadiusX, Center.Y - RadiusY, RadiusX * 2, RadiusY * 2);
    }

    public override DrawingElement Clone()
    {
        return new EllipseElement
        {
            Center = Center,
            RadiusX = RadiusX,
            RadiusY = RadiusY,
            StrokeColor = StrokeColor,
            StrokeThickness = StrokeThickness,
            FillColor = FillColor
        };
    }
}

public class FreeDrawElement : DrawingElement
{
    public List<Point> Points { get; set; } = new();

    public override void Draw(DrawingContext dc)
    {
        if (Points.Count < 2) return;
        
        var pen = new Pen(new SolidColorBrush(StrokeColor), StrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        
        for (int i = 1; i < Points.Count; i++)
        {
            dc.DrawLine(pen, Points[i - 1], Points[i]);
        }
    }

    public override Rect GetBounds()
    {
        if (Points.Count == 0) return Rect.Empty;
        
        double minX = Points.Min(p => p.X);
        double minY = Points.Min(p => p.Y);
        double maxX = Points.Max(p => p.X);
        double maxY = Points.Max(p => p.Y);
        
        return new Rect(minX, minY, maxX - minX, maxY - minY);
    }

    public override DrawingElement Clone()
    {
        return new FreeDrawElement
        {
            Points = Points.Select(p => new Point(p.X, p.Y)).ToList(),
            StrokeColor = StrokeColor,
            StrokeThickness = StrokeThickness
        };
    }
}

public class TextElement : DrawingElement
{
    public Point Position { get; set; }
    public string Text { get; set; } = string.Empty;
    public double FontSize { get; set; } = 16;
    public string FontFamily { get; set; } = "Segoe UI";
    public bool IsBold { get; set; }

    public override void Draw(DrawingContext dc)
    {
        if (string.IsNullOrEmpty(Text)) return;
        
        var typeface = new Typeface(new FontFamily(FontFamily), 
            FontStyles.Normal, 
            IsBold ? FontWeights.Bold : FontWeights.Normal, 
            FontStretches.Normal);
        
        var formattedText = new FormattedText(
            Text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            FontSize,
            new SolidColorBrush(StrokeColor),
            VisualTreeHelper.GetDpi(Application.Current.MainWindow).PixelsPerDip);
        
        dc.DrawText(formattedText, Position);
    }

    public override Rect GetBounds()
    {
        if (string.IsNullOrEmpty(Text)) return new Rect(Position, new Size(0, 0));
        
        var typeface = new Typeface(new FontFamily(FontFamily), 
            FontStyles.Normal, 
            IsBold ? FontWeights.Bold : FontWeights.Normal, 
            FontStretches.Normal);
        
        var formattedText = new FormattedText(
            Text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            FontSize,
            Brushes.Black,
            96);
        
        return new Rect(Position, new Size(formattedText.Width, formattedText.Height));
    }

    public override DrawingElement Clone()
    {
        return new TextElement
        {
            Position = Position,
            Text = Text,
            FontSize = FontSize,
            FontFamily = FontFamily,
            IsBold = IsBold,
            StrokeColor = StrokeColor,
            StrokeThickness = StrokeThickness
        };
    }
}
