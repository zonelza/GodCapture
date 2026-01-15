using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Rectangle = System.Drawing.Rectangle;
using Point = System.Windows.Point;

namespace ScreenCapture.Views;

public partial class RegionSelectionWindow : Window
{
    private Point _startPoint;
    private bool _isSelecting;
    
    public Rectangle SelectedRegion { get; private set; }
    public bool RegionSelected { get; private set; }

    public RegionSelectionWindow()
    {
        InitializeComponent();
        
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _startPoint = e.GetPosition(SelectionCanvas);
        _isSelecting = true;
        
        SelectionRect.Visibility = Visibility.Visible;
        SizeIndicator.Visibility = Visibility.Visible;
        
        Canvas.SetLeft(SelectionRect, _startPoint.X);
        Canvas.SetTop(SelectionRect, _startPoint.Y);
        SelectionRect.Width = 0;
        SelectionRect.Height = 0;
        
        CaptureMouse();
    }

    private void Window_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isSelecting) return;

        var currentPoint = e.GetPosition(SelectionCanvas);
        
        var x = Math.Min(_startPoint.X, currentPoint.X);
        var y = Math.Min(_startPoint.Y, currentPoint.Y);
        var width = Math.Abs(currentPoint.X - _startPoint.X);
        var height = Math.Abs(currentPoint.Y - _startPoint.Y);

        Canvas.SetLeft(SelectionRect, x);
        Canvas.SetTop(SelectionRect, y);
        SelectionRect.Width = width;
        SelectionRect.Height = height;

        SizeText.Text = $"{(int)width} × {(int)height}";
        Canvas.SetLeft(SizeIndicator, x);
        Canvas.SetTop(SizeIndicator, y - 30);
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isSelecting) return;
        
        _isSelecting = false;
        ReleaseMouseCapture();

        var width = SelectionRect.Width;
        var height = SelectionRect.Height;

        if (width > 10 && height > 10)
        {
            var x = Canvas.GetLeft(SelectionRect) + SystemParameters.VirtualScreenLeft;
            var y = Canvas.GetTop(SelectionRect) + SystemParameters.VirtualScreenTop;
            
            SelectedRegion = new Rectangle((int)x, (int)y, (int)width, (int)height);
            RegionSelected = true;
            DialogResult = true;
        }
        
        Close();
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            RegionSelected = false;
            DialogResult = false;
            Close();
        }
    }
}
