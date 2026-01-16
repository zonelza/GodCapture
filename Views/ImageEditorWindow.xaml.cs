using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ScreenCapture.Models;
using Point = System.Windows.Point;
using Color = System.Windows.Media.Color;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using RadioButton = System.Windows.Controls.RadioButton;
using Rectangle = System.Windows.Shapes.Rectangle;
using Brushes = System.Windows.Media.Brushes;
using Pen = System.Windows.Media.Pen;
using FontFamily = System.Windows.Media.FontFamily;
using MessageBox = System.Windows.MessageBox;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace ScreenCapture.Views;

public partial class ImageEditorWindow : Window
{
    private BitmapSource _originalImage;
    private BitmapSource _currentImage;
    private EditTool _currentTool = EditTool.Select;
    private Color _currentColor = Colors.Red;
    private double _strokeWidth = 3;
    private double _fontSize = 32;
    private double _zoomLevel = 1.0;
    
    private readonly List<DrawingElement> _elements = new();
    private readonly Stack<List<DrawingElement>> _undoStack = new();
    private readonly Stack<List<DrawingElement>> _redoStack = new();
    
    private Point _startPoint;
    private bool _isDrawing;
    private FreeDrawElement? _currentFreeDrawElement;
    private Shape? _previewShape;
    
    // Selection
    private DrawingElement? _selectedElement;
    private bool _isDraggingSelection;
    private bool _selectionStateSaved;
    private Point _selectionDragOrigin;
    
    // Crop related
    private bool _isCropping;
    private bool _isResizingCrop;
    private string _cropResizeHandle = "";
    private Point _cropStart;
    private Rect _cropRect;
    
    public BitmapSource? EditedImage { get; private set; }
    public bool ImageEdited { get; private set; }

    public ImageEditorWindow(BitmapSource image)
    {
        InitializeComponent();
        _originalImage = image;
        _currentImage = image;
        
        Loaded += ImageEditorWindow_Loaded;
        KeyDown += ImageEditorWindow_KeyDown;
    }

    private void ImageEditorWindow_Loaded(object sender, RoutedEventArgs e)
    {
        MainImage.Source = _currentImage;
        SetZoom(1.0); // 默认100%缩放
        UpdateStatus("Ready");
    }

    private void ImageEditorWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (_currentTool == EditTool.Crop && CropCanvas.Visibility == Visibility.Visible)
            {
                CancelCrop();
            }
            else if (TextInputCanvas.Visibility == Visibility.Visible)
            {
                CancelTextInput();
            }
            else if (_selectedElement != null)
            {
                SelectElement(null);
            }
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.Z)
            {
                Undo();
                e.Handled = true;
            }
            else if (e.Key == Key.Y)
            {
                Redo();
                e.Handled = true;
            }
        }
        else if (e.Key == Key.Delete && _selectedElement != null)
        {
            SaveUndoState();
            _elements.Remove(_selectedElement);
            SelectElement(null);
            RedrawElements();
            e.Handled = true;
        }
    }

    private void UpdateImageSize()
    {
        ImageSizeText.Text = $"{_currentImage.PixelWidth} x {_currentImage.PixelHeight}";
        
        MainImage.Width = _currentImage.PixelWidth * _zoomLevel;
        MainImage.Height = _currentImage.PixelHeight * _zoomLevel;
        DrawingCanvas.Width = MainImage.Width;
        DrawingCanvas.Height = MainImage.Height;
        SelectionCanvas.Width = MainImage.Width;
        SelectionCanvas.Height = MainImage.Height;
        CropCanvas.Width = MainImage.Width;
        CropCanvas.Height = MainImage.Height;
        TextInputCanvas.Width = MainImage.Width;
        TextInputCanvas.Height = MainImage.Height;
        CheckerboardBorder.Width = MainImage.Width;
        CheckerboardBorder.Height = MainImage.Height;
        UpdateSelectionVisual();
    }

    private void UpdateStatus(string message)
    {
        StatusText.Text = message;
    }

    #region Tool Selection

    private void Tool_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.Tag is string toolName)
        {
            _currentTool = toolName switch
            {
                "Select" => EditTool.Select,
                "Crop" => EditTool.Crop,
                "Draw" => EditTool.Draw,
                "Text" => EditTool.Text,
                "Rectangle" => EditTool.Rectangle,
                "Ellipse" => EditTool.Ellipse,
                "Arrow" => EditTool.Arrow,
                "Line" => EditTool.Line,
                _ => EditTool.Select
            };
            
            // Show/hide text options
            FontSizeLabel.Visibility = _currentTool == EditTool.Text ? Visibility.Visible : Visibility.Collapsed;
            FontSizeCombo.Visibility = _currentTool == EditTool.Text ? Visibility.Visible : Visibility.Collapsed;
            
            // Handle crop tool
            if (_currentTool == EditTool.Crop)
            {
                StartCropMode();
            }
            else
            {
                CancelCrop();
            }
            
            UpdateStatus($"Tool: {toolName}");
        }
    }

    #endregion

    #region Color and Stroke

    private void ColorPicker_Click(object sender, MouseButtonEventArgs e)
    {
        var dialog = new System.Windows.Forms.ColorDialog
        {
            Color = System.Drawing.Color.FromArgb(_currentColor.A, _currentColor.R, _currentColor.G, _currentColor.B),
            FullOpen = true
        };
        
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            _currentColor = Color.FromArgb(dialog.Color.A, dialog.Color.R, dialog.Color.G, dialog.Color.B);
            ColorPickerBorder.Background = new SolidColorBrush(_currentColor);
        }
    }

    private void PresetColor_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border border && border.Tag is string colorStr)
        {
            _currentColor = (Color)ColorConverter.ConvertFromString(colorStr);
            ColorPickerBorder.Background = new SolidColorBrush(_currentColor);
        }
    }

    private void StrokeWidth_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (StrokeWidthText != null)
        {
            _strokeWidth = Math.Round(e.NewValue);
            StrokeWidthText.Text = _strokeWidth.ToString();
        }
    }

    private void FontSize_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (FontSizeCombo.SelectedItem is ComboBoxItem item && item.Content is string sizeStr)
        {
            if (double.TryParse(sizeStr, out double size))
            {
                _fontSize = size;
            }
        }
    }

    #endregion

    #region Zoom

    private void BtnZoomIn_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(_zoomLevel * 1.25);
    }

    private void BtnZoomOut_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(_zoomLevel / 1.25);
    }

    private void BtnFitToWindow_Click(object sender, RoutedEventArgs e)
    {
        FitToWindow();
    }

    private void FitToWindow()
    {
        var scrollViewerWidth = ScrollViewer.ActualWidth - 40;
        var scrollViewerHeight = ScrollViewer.ActualHeight - 40;
        
        if (scrollViewerWidth <= 0 || scrollViewerHeight <= 0)
        {
            scrollViewerWidth = 800;
            scrollViewerHeight = 500;
        }
        
        var scaleX = scrollViewerWidth / _currentImage.PixelWidth;
        var scaleY = scrollViewerHeight / _currentImage.PixelHeight;
        
        SetZoom(Math.Min(scaleX, scaleY));
    }

    private void SetZoom(double zoom)
    {
        _zoomLevel = Math.Max(0.1, Math.Min(5.0, zoom));
        ZoomText.Text = $"{(int)(_zoomLevel * 100)}%";
        UpdateImageSize();
        RedrawElements();
    }

    #endregion

    #region Transform Operations

    private void BtnFlipH_Click(object sender, RoutedEventArgs e)
    {
        FlattenAndTransform(() =>
        {
            var transform = new ScaleTransform(-1, 1, _currentImage.PixelWidth / 2.0, _currentImage.PixelHeight / 2.0);
            _currentImage = new TransformedBitmap(_currentImage, transform);
        });
        UpdateStatus("Flipped horizontally");
    }

    private void BtnFlipV_Click(object sender, RoutedEventArgs e)
    {
        FlattenAndTransform(() =>
        {
            var transform = new ScaleTransform(1, -1, _currentImage.PixelWidth / 2.0, _currentImage.PixelHeight / 2.0);
            _currentImage = new TransformedBitmap(_currentImage, transform);
        });
        UpdateStatus("Flipped vertically");
    }

    private void BtnRotateLeft_Click(object sender, RoutedEventArgs e)
    {
        FlattenAndTransform(() =>
        {
            var transform = new RotateTransform(-90);
            _currentImage = new TransformedBitmap(_currentImage, transform);
        });
        UpdateStatus("Rotated left 90°");
    }

    private void BtnRotateRight_Click(object sender, RoutedEventArgs e)
    {
        FlattenAndTransform(() =>
        {
            var transform = new RotateTransform(90);
            _currentImage = new TransformedBitmap(_currentImage, transform);
        });
        UpdateStatus("Rotated right 90°");
    }

    private void BtnResize_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Window
        {
            Title = "Resize Image",
            Width = 350,
            Height = 220,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = (System.Windows.Media.Brush)FindResource("BackgroundBrush")
        };

        var grid = new Grid { Margin = new Thickness(20) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(15) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(15) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var currentWidth = _currentImage.PixelWidth;
        var currentHeight = _currentImage.PixelHeight;

        var widthPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        widthPanel.Children.Add(new TextBlock 
        { 
            Text = "Width:", 
            Width = 80, 
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush")
        });
        var widthBox = new System.Windows.Controls.TextBox 
        { 
            Width = 100, 
            Text = currentWidth.ToString(),
            VerticalAlignment = VerticalAlignment.Center
        };
        widthPanel.Children.Add(widthBox);
        widthPanel.Children.Add(new TextBlock 
        { 
            Text = " px", 
            Margin = new Thickness(5, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
        });
        Grid.SetRow(widthPanel, 0);
        grid.Children.Add(widthPanel);

        var heightPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        heightPanel.Children.Add(new TextBlock 
        { 
            Text = "Height:", 
            Width = 80, 
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush")
        });
        var heightBox = new System.Windows.Controls.TextBox 
        { 
            Width = 100, 
            Text = currentHeight.ToString(),
            VerticalAlignment = VerticalAlignment.Center
        };
        heightPanel.Children.Add(heightBox);
        heightPanel.Children.Add(new TextBlock 
        { 
            Text = " px", 
            Margin = new Thickness(5, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
        });
        Grid.SetRow(heightPanel, 2);
        grid.Children.Add(heightPanel);

        var lockAspectCheck = new System.Windows.Controls.CheckBox 
        { 
            Content = "Lock aspect ratio", 
            IsChecked = true,
            Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush")
        };
        Grid.SetRow(lockAspectCheck, 4);
        grid.Children.Add(lockAspectCheck);

        double aspectRatio = (double)currentWidth / currentHeight;

        widthBox.TextChanged += (s, args) =>
        {
            if (lockAspectCheck.IsChecked == true && int.TryParse(widthBox.Text, out int w) && w > 0)
            {
                heightBox.TextChanged -= null;
                heightBox.Text = ((int)(w / aspectRatio)).ToString();
            }
        };

        heightBox.TextChanged += (s, args) =>
        {
            if (lockAspectCheck.IsChecked == true && int.TryParse(heightBox.Text, out int h) && h > 0)
            {
                widthBox.TextChanged -= null;
                widthBox.Text = ((int)(h * aspectRatio)).ToString();
            }
        };

        var buttonPanel = new StackPanel 
        { 
            Orientation = System.Windows.Controls.Orientation.Horizontal, 
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right 
        };
        var okButton = new System.Windows.Controls.Button 
        { 
            Content = "OK", 
            Width = 80, 
            Margin = new Thickness(0, 0, 10, 0),
            Style = (Style)FindResource("PrimaryButtonStyle")
        };
        var cancelButton = new System.Windows.Controls.Button 
        { 
            Content = "Cancel", 
            Width = 80,
            Style = (Style)FindResource("SecondaryButtonStyle")
        };
        buttonPanel.Children.Add(okButton);
        buttonPanel.Children.Add(cancelButton);
        Grid.SetRow(buttonPanel, 6);
        grid.Children.Add(buttonPanel);

        dialog.Content = grid;

        bool? result = false;
        okButton.Click += (s, args) => { result = true; dialog.Close(); };
        cancelButton.Click += (s, args) => { result = false; dialog.Close(); };

        if (dialog.ShowDialog() == true || result == true)
        {
            if (int.TryParse(widthBox.Text, out int newWidth) && 
                int.TryParse(heightBox.Text, out int newHeight) &&
                newWidth > 0 && newHeight > 0 && newWidth <= 10000 && newHeight <= 10000)
            {
                FlattenAndTransform(() =>
                {
                    var resized = new TransformedBitmap(_currentImage, 
                        new ScaleTransform((double)newWidth / currentWidth, (double)newHeight / currentHeight));
                    _currentImage = resized;
                });
                UpdateStatus($"Resized to {newWidth}x{newHeight}");
            }
        }
    }

    private void FlattenAndTransform(Action transformAction)
    {
        SaveUndoState();
        FlattenDrawings();
        transformAction();
        MainImage.Source = _currentImage;
        UpdateImageSize();
        _elements.Clear();
        RedrawElements();
    }

    #endregion

    #region Crop

    private void StartCropMode()
    {
        CropCanvas.Visibility = Visibility.Visible;
        CropRect.Visibility = Visibility.Collapsed;
        CropOverlay.Data = null;
        HideCropHandles();
        UpdateStatus("Click and drag to select crop area. Press Enter to apply, Escape to cancel.");
    }

    private void CancelCrop()
    {
        CropCanvas.Visibility = Visibility.Collapsed;
        _isCropping = false;
        _isResizingCrop = false;
        HideCropHandles();
    }

    private void CropCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isCropping = true;
        _cropStart = e.GetPosition(CropCanvas);
        CropRect.Visibility = Visibility.Visible;
        Canvas.SetLeft(CropRect, _cropStart.X);
        Canvas.SetTop(CropRect, _cropStart.Y);
        CropRect.Width = 0;
        CropRect.Height = 0;
        CropCanvas.CaptureMouse();
    }

    private void CropCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isCropping) return;
        
        var currentPoint = e.GetPosition(CropCanvas);
        
        var x = Math.Min(_cropStart.X, currentPoint.X);
        var y = Math.Min(_cropStart.Y, currentPoint.Y);
        var width = Math.Abs(currentPoint.X - _cropStart.X);
        var height = Math.Abs(currentPoint.Y - _cropStart.Y);
        
        // Clamp to canvas bounds
        x = Math.Max(0, x);
        y = Math.Max(0, y);
        width = Math.Min(width, CropCanvas.Width - x);
        height = Math.Min(height, CropCanvas.Height - y);
        
        _cropRect = new Rect(x, y, width, height);
        
        Canvas.SetLeft(CropRect, x);
        Canvas.SetTop(CropRect, y);
        CropRect.Width = width;
        CropRect.Height = height;
        
        UpdateCropOverlay();
    }

    private void CropCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isCropping) return;
        
        _isCropping = false;
        CropCanvas.ReleaseMouseCapture();
        
        if (_cropRect.Width > 10 && _cropRect.Height > 10)
        {
            UpdateStatus($"Crop area: {(int)(_cropRect.Width / _zoomLevel)} x {(int)(_cropRect.Height / _zoomLevel)}. Press Enter or Right-click to apply, Escape to cancel.");
            UpdateCropHandles();
            
            // Apply crop on double-click or Enter key
            PreviewKeyDown += CropKeyHandler;
        }
    }

    private void CropCanvas_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_cropRect.Width > 10 && _cropRect.Height > 10)
        {
            ApplyCrop();
            PreviewKeyDown -= CropKeyHandler;
            e.Handled = true;
        }
    }

    private void CropKeyHandler(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _cropRect.Width > 0 && _cropRect.Height > 0)
        {
            ApplyCrop();
            PreviewKeyDown -= CropKeyHandler;
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CancelCrop();
            ToolSelect.IsChecked = true;
            PreviewKeyDown -= CropKeyHandler;
            e.Handled = true;
        }
    }

    private void ApplyCrop()
    {
        SaveUndoState();
        FlattenDrawings();
        
        // Convert screen coordinates to image coordinates
        var x = (int)(_cropRect.X / _zoomLevel);
        var y = (int)(_cropRect.Y / _zoomLevel);
        var width = (int)(_cropRect.Width / _zoomLevel);
        var height = (int)(_cropRect.Height / _zoomLevel);
        
        // Clamp to image bounds
        x = Math.Max(0, Math.Min(x, _currentImage.PixelWidth - 1));
        y = Math.Max(0, Math.Min(y, _currentImage.PixelHeight - 1));
        width = Math.Min(width, _currentImage.PixelWidth - x);
        height = Math.Min(height, _currentImage.PixelHeight - y);
        
        if (width > 0 && height > 0)
        {
            var croppedBitmap = new CroppedBitmap(_currentImage, new Int32Rect(x, y, width, height));
            _currentImage = ConvertToWriteableBitmap(croppedBitmap);
            MainImage.Source = _currentImage;
            _elements.Clear();
            UpdateImageSize();
            RedrawElements();
            UpdateStatus($"Cropped to {width} x {height}");
        }
        
        CancelCrop();
        ToolSelect.IsChecked = true;
    }

    private void UpdateCropOverlay()
    {
        var canvasWidth = CropCanvas.Width;
        var canvasHeight = CropCanvas.Height;
        
        var geometry = new CombinedGeometry(
            GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(0, 0, canvasWidth, canvasHeight)),
            new RectangleGeometry(_cropRect));
        
        CropOverlay.Data = geometry;
    }

    private void UpdateCropHandles()
    {
        if (_cropRect.Width < 10 || _cropRect.Height < 10)
        {
            HideCropHandles();
            return;
        }

        var left = _cropRect.Left;
        var top = _cropRect.Top;
        var right = _cropRect.Right;
        var bottom = _cropRect.Bottom;
        var centerX = left + _cropRect.Width / 2;
        var centerY = top + _cropRect.Height / 2;

        Canvas.SetLeft(CropHandleTopLeft, left - 4);
        Canvas.SetTop(CropHandleTopLeft, top - 4);
        CropHandleTopLeft.Visibility = Visibility.Visible;

        Canvas.SetLeft(CropHandleTop, centerX - 4);
        Canvas.SetTop(CropHandleTop, top - 4);
        CropHandleTop.Visibility = Visibility.Visible;

        Canvas.SetLeft(CropHandleTopRight, right - 4);
        Canvas.SetTop(CropHandleTopRight, top - 4);
        CropHandleTopRight.Visibility = Visibility.Visible;

        Canvas.SetLeft(CropHandleRight, right - 4);
        Canvas.SetTop(CropHandleRight, centerY - 4);
        CropHandleRight.Visibility = Visibility.Visible;

        Canvas.SetLeft(CropHandleBottomRight, right - 4);
        Canvas.SetTop(CropHandleBottomRight, bottom - 4);
        CropHandleBottomRight.Visibility = Visibility.Visible;

        Canvas.SetLeft(CropHandleBottom, centerX - 4);
        Canvas.SetTop(CropHandleBottom, bottom - 4);
        CropHandleBottom.Visibility = Visibility.Visible;

        Canvas.SetLeft(CropHandleBottomLeft, left - 4);
        Canvas.SetTop(CropHandleBottomLeft, bottom - 4);
        CropHandleBottomLeft.Visibility = Visibility.Visible;

        Canvas.SetLeft(CropHandleLeft, left - 4);
        Canvas.SetTop(CropHandleLeft, centerY - 4);
        CropHandleLeft.Visibility = Visibility.Visible;
    }

    private void HideCropHandles()
    {
        CropHandleTopLeft.Visibility = Visibility.Collapsed;
        CropHandleTop.Visibility = Visibility.Collapsed;
        CropHandleTopRight.Visibility = Visibility.Collapsed;
        CropHandleRight.Visibility = Visibility.Collapsed;
        CropHandleBottomRight.Visibility = Visibility.Collapsed;
        CropHandleBottom.Visibility = Visibility.Collapsed;
        CropHandleBottomLeft.Visibility = Visibility.Collapsed;
        CropHandleLeft.Visibility = Visibility.Collapsed;
    }

    private void CropHandle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Rectangle handle && handle.Tag is string tag)
        {
            _isResizingCrop = true;
            _cropResizeHandle = tag;
            _cropStart = e.GetPosition(CropCanvas);
            handle.CaptureMouse();
            e.Handled = true;
        }
    }

    private void CropHandle_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isResizingCrop) return;

        var currentPoint = e.GetPosition(CropCanvas);
        var deltaX = currentPoint.X - _cropStart.X;
        var deltaY = currentPoint.Y - _cropStart.Y;

        var newRect = _cropRect;

        switch (_cropResizeHandle)
        {
            case "TopLeft":
                newRect.X = Math.Max(0, Math.Min(_cropRect.Right - 20, _cropRect.X + deltaX));
                newRect.Y = Math.Max(0, Math.Min(_cropRect.Bottom - 20, _cropRect.Y + deltaY));
                newRect.Width = _cropRect.Right - newRect.X;
                newRect.Height = _cropRect.Bottom - newRect.Y;
                break;
            case "Top":
                newRect.Y = Math.Max(0, Math.Min(_cropRect.Bottom - 20, _cropRect.Y + deltaY));
                newRect.Height = _cropRect.Bottom - newRect.Y;
                break;
            case "TopRight":
                newRect.Y = Math.Max(0, Math.Min(_cropRect.Bottom - 20, _cropRect.Y + deltaY));
                newRect.Width = Math.Max(20, Math.Min(CropCanvas.Width - _cropRect.X, _cropRect.Width + deltaX));
                newRect.Height = _cropRect.Bottom - newRect.Y;
                break;
            case "Right":
                newRect.Width = Math.Max(20, Math.Min(CropCanvas.Width - _cropRect.X, _cropRect.Width + deltaX));
                break;
            case "BottomRight":
                newRect.Width = Math.Max(20, Math.Min(CropCanvas.Width - _cropRect.X, _cropRect.Width + deltaX));
                newRect.Height = Math.Max(20, Math.Min(CropCanvas.Height - _cropRect.Y, _cropRect.Height + deltaY));
                break;
            case "Bottom":
                newRect.Height = Math.Max(20, Math.Min(CropCanvas.Height - _cropRect.Y, _cropRect.Height + deltaY));
                break;
            case "BottomLeft":
                newRect.X = Math.Max(0, Math.Min(_cropRect.Right - 20, _cropRect.X + deltaX));
                newRect.Width = _cropRect.Right - newRect.X;
                newRect.Height = Math.Max(20, Math.Min(CropCanvas.Height - _cropRect.Y, _cropRect.Height + deltaY));
                break;
            case "Left":
                newRect.X = Math.Max(0, Math.Min(_cropRect.Right - 20, _cropRect.X + deltaX));
                newRect.Width = _cropRect.Right - newRect.X;
                break;
        }

        _cropRect = newRect;
        _cropStart = currentPoint;

        Canvas.SetLeft(CropRect, _cropRect.X);
        Canvas.SetTop(CropRect, _cropRect.Y);
        CropRect.Width = _cropRect.Width;
        CropRect.Height = _cropRect.Height;

        UpdateCropOverlay();
        UpdateCropHandles();
        UpdateStatus($"Crop area: {(int)(_cropRect.Width / _zoomLevel)} x {(int)(_cropRect.Height / _zoomLevel)}");

        e.Handled = true;
    }

    private void CropHandle_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isResizingCrop) return;

        _isResizingCrop = false;
        _cropResizeHandle = "";
        if (sender is Rectangle handle)
        {
            handle.ReleaseMouseCapture();
        }

        if (_cropRect.Width > 10 && _cropRect.Height > 10)
        {
            UpdateStatus($"Crop area: {(int)(_cropRect.Width / _zoomLevel)} x {(int)(_cropRect.Height / _zoomLevel)}. Press Enter or Right-click to apply, Escape to cancel.");
            PreviewKeyDown += CropKeyHandler;
        }

        e.Handled = true;
    }

    #endregion

    #region Drawing

    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _startPoint = e.GetPosition(DrawingCanvas);

        if (_currentTool == EditTool.Select)
        {
            HandleSelectionMouseDown(_startPoint);
            return;
        }

        if (_currentTool == EditTool.Crop) return;
        
        if (_currentTool == EditTool.Text)
        {
            ShowTextInput(_startPoint);
            return;
        }
        
        _isDrawing = true;
        SaveUndoState();
        
        if (_currentTool == EditTool.Draw)
        {
            _currentFreeDrawElement = new FreeDrawElement
            {
                StrokeColor = _currentColor,
                StrokeThickness = _strokeWidth
            };
            _currentFreeDrawElement.Points.Add(new Point(_startPoint.X / _zoomLevel, _startPoint.Y / _zoomLevel));
        }
        else
        {
            CreatePreviewShape();
        }
        
        DrawingCanvas.CaptureMouse();
    }

    private void Canvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (_currentTool == EditTool.Select)
        {
            if (_isDraggingSelection && _selectedElement != null)
            {
                HandleSelectionMouseMove(e.GetPosition(DrawingCanvas));
            }
            return;
        }

        if (!_isDrawing) return;
        
        var currentPoint = e.GetPosition(DrawingCanvas);
        
        if (_currentTool == EditTool.Draw && _currentFreeDrawElement != null)
        {
            _currentFreeDrawElement.Points.Add(new Point(currentPoint.X / _zoomLevel, currentPoint.Y / _zoomLevel));
            DrawFreeDrawPreview();
        }
        else if (_previewShape != null)
        {
            UpdatePreviewShape(currentPoint);
        }
    }

    private void Canvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_currentTool == EditTool.Select)
        {
            if (_isDraggingSelection)
            {
                _isDraggingSelection = false;
                _selectionStateSaved = false;
                DrawingCanvas.ReleaseMouseCapture();
            }
            return;
        }
        
        if (!_isDrawing) return;
        
        _isDrawing = false;
        DrawingCanvas.ReleaseMouseCapture();
        
        var endPoint = e.GetPosition(DrawingCanvas);
        
        if (_currentTool == EditTool.Draw && _currentFreeDrawElement != null)
        {
            if (_currentFreeDrawElement.Points.Count > 1)
            {
                _elements.Add(_currentFreeDrawElement);
            }
            _currentFreeDrawElement = null;
            // Remove preview line
            if (_freeDrawPreviewLine != null)
            {
                DrawingCanvas.Children.Remove(_freeDrawPreviewLine);
                _freeDrawPreviewLine = null;
            }
        }
        else if (_previewShape != null)
        {
            CreateElementFromPreview(endPoint);
            DrawingCanvas.Children.Remove(_previewShape);
            _previewShape = null;
        }
        
        _redoStack.Clear();
        RedrawElements();
    }

    private void CreatePreviewShape()
    {
        _previewShape = _currentTool switch
        {
            EditTool.Rectangle => new Rectangle
            {
                Stroke = new SolidColorBrush(_currentColor),
                StrokeThickness = _strokeWidth,
                Fill = Brushes.Transparent
            },
            EditTool.Ellipse => new Ellipse
            {
                Stroke = new SolidColorBrush(_currentColor),
                StrokeThickness = _strokeWidth,
                Fill = Brushes.Transparent
            },
            EditTool.Line or EditTool.Arrow => new Line
            {
                Stroke = new SolidColorBrush(_currentColor),
                StrokeThickness = _strokeWidth,
                X1 = _startPoint.X,
                Y1 = _startPoint.Y
            },
            _ => null
        };
        
        if (_previewShape != null)
        {
            DrawingCanvas.Children.Add(_previewShape);
        }
    }

    private void UpdatePreviewShape(Point currentPoint)
    {
        switch (_currentTool)
        {
            case EditTool.Rectangle:
            case EditTool.Ellipse:
                var x = Math.Min(_startPoint.X, currentPoint.X);
                var y = Math.Min(_startPoint.Y, currentPoint.Y);
                var width = Math.Abs(currentPoint.X - _startPoint.X);
                var height = Math.Abs(currentPoint.Y - _startPoint.Y);
                
                // If Shift is pressed and drawing ellipse, make it a circle
                if (_currentTool == EditTool.Ellipse && (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift)))
                {
                    var size = Math.Min(width, height);
                    width = size;
                    height = size;
                }
                
                if (_previewShape != null)
                {
                    Canvas.SetLeft(_previewShape, x);
                    Canvas.SetTop(_previewShape, y);
                    _previewShape.Width = width;
                    _previewShape.Height = height;
                }
                break;
                
            case EditTool.Line:
            case EditTool.Arrow:
                if (_previewShape is Line line)
                {
                    line.X2 = currentPoint.X;
                    line.Y2 = currentPoint.Y;
                }
                break;
        }
    }

    private void CreateElementFromPreview(Point endPoint)
    {
        DrawingElement? element = null;
        
        var startScaled = new Point(_startPoint.X / _zoomLevel, _startPoint.Y / _zoomLevel);
        var endScaled = new Point(endPoint.X / _zoomLevel, endPoint.Y / _zoomLevel);
        
        switch (_currentTool)
        {
            case EditTool.Rectangle:
                var rectX = Math.Min(startScaled.X, endScaled.X);
                var rectY = Math.Min(startScaled.Y, endScaled.Y);
                var rectW = Math.Abs(endScaled.X - startScaled.X);
                var rectH = Math.Abs(endScaled.Y - startScaled.Y);
                
                if (rectW > 2 && rectH > 2)
                {
                    element = new RectangleElement
                    {
                        Bounds = new Rect(rectX, rectY, rectW, rectH),
                        StrokeColor = _currentColor,
                        StrokeThickness = _strokeWidth
                    };
                }
                break;
                
            case EditTool.Ellipse:
                var ellipseX = Math.Min(startScaled.X, endScaled.X);
                var ellipseY = Math.Min(startScaled.Y, endScaled.Y);
                var ellipseW = Math.Abs(endScaled.X - startScaled.X);
                var ellipseH = Math.Abs(endScaled.Y - startScaled.Y);
                
                // If Shift was pressed, make it a circle
                if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift))
                {
                    var size = Math.Min(ellipseW, ellipseH);
                    ellipseW = size;
                    ellipseH = size;
                }
                
                if (ellipseW > 2 && ellipseH > 2)
                {
                    element = new EllipseElement
                    {
                        Center = new Point(ellipseX + ellipseW / 2, ellipseY + ellipseH / 2),
                        RadiusX = ellipseW / 2,
                        RadiusY = ellipseH / 2,
                        StrokeColor = _currentColor,
                        StrokeThickness = _strokeWidth
                    };
                }
                break;
                
            case EditTool.Line:
                if (Math.Abs(endScaled.X - startScaled.X) > 2 || Math.Abs(endScaled.Y - startScaled.Y) > 2)
                {
                    element = new LineElement
                    {
                        StartPoint = startScaled,
                        EndPoint = endScaled,
                        StrokeColor = _currentColor,
                        StrokeThickness = _strokeWidth
                    };
                }
                break;
                
            case EditTool.Arrow:
                if (Math.Abs(endScaled.X - startScaled.X) > 2 || Math.Abs(endScaled.Y - startScaled.Y) > 2)
                {
                    element = new ArrowElement
                    {
                        StartPoint = startScaled,
                        EndPoint = endScaled,
                        StrokeColor = _currentColor,
                        StrokeThickness = _strokeWidth
                    };
                }
                break;
        }
        
        if (element != null)
        {
            _elements.Add(element);
        }
    }

    private Polyline? _freeDrawPreviewLine;

    private void DrawFreeDrawPreview()
    {
        if (_currentFreeDrawElement == null || _currentFreeDrawElement.Points.Count < 2) return;
        
        // Remove old preview line if exists
        if (_freeDrawPreviewLine != null)
        {
            DrawingCanvas.Children.Remove(_freeDrawPreviewLine);
        }
        
        // Create polyline for real-time preview
        _freeDrawPreviewLine = new Polyline
        {
            Stroke = new SolidColorBrush(_currentFreeDrawElement.StrokeColor),
            StrokeThickness = _currentFreeDrawElement.StrokeThickness * _zoomLevel,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        
        foreach (var point in _currentFreeDrawElement.Points)
        {
            _freeDrawPreviewLine.Points.Add(new Point(point.X * _zoomLevel, point.Y * _zoomLevel));
        }
        
        DrawingCanvas.Children.Add(_freeDrawPreviewLine);
    }

    private void RedrawElements()
    {
        DrawingCanvas.Children.Clear();
        
        foreach (var element in _elements)
        {
            DrawElementOnCanvas(element);
        }

        UpdateSelectionVisual();
    }

    private void DrawElementOnCanvas(DrawingElement element)
    {
        Shape? shape = null;
        
        switch (element)
        {
            case RectangleElement rect:
                shape = new Rectangle
                {
                    Width = rect.Bounds.Width * _zoomLevel,
                    Height = rect.Bounds.Height * _zoomLevel,
                    Stroke = new SolidColorBrush(rect.StrokeColor),
                    StrokeThickness = rect.StrokeThickness * _zoomLevel,
                    Fill = rect.FillColor.HasValue ? new SolidColorBrush(rect.FillColor.Value) : Brushes.Transparent
                };
                Canvas.SetLeft(shape, rect.Bounds.X * _zoomLevel);
                Canvas.SetTop(shape, rect.Bounds.Y * _zoomLevel);
                break;
                
            case EllipseElement ellipse:
                shape = new Ellipse
                {
                    Width = ellipse.RadiusX * 2 * _zoomLevel,
                    Height = ellipse.RadiusY * 2 * _zoomLevel,
                    Stroke = new SolidColorBrush(ellipse.StrokeColor),
                    StrokeThickness = ellipse.StrokeThickness * _zoomLevel,
                    Fill = ellipse.FillColor.HasValue ? new SolidColorBrush(ellipse.FillColor.Value) : Brushes.Transparent
                };
                Canvas.SetLeft(shape, (ellipse.Center.X - ellipse.RadiusX) * _zoomLevel);
                Canvas.SetTop(shape, (ellipse.Center.Y - ellipse.RadiusY) * _zoomLevel);
                break;
                
            case LineElement line:
                shape = new Line
                {
                    X1 = line.StartPoint.X * _zoomLevel,
                    Y1 = line.StartPoint.Y * _zoomLevel,
                    X2 = line.EndPoint.X * _zoomLevel,
                    Y2 = line.EndPoint.Y * _zoomLevel,
                    Stroke = new SolidColorBrush(line.StrokeColor),
                    StrokeThickness = line.StrokeThickness * _zoomLevel
                };
                break;
                
            case ArrowElement arrow:
                DrawArrowOnCanvas(arrow);
                return;
                
            case FreeDrawElement freeDraw:
                if (freeDraw.Points.Count >= 2)
                {
                    var polyline = new Polyline
                    {
                        Stroke = new SolidColorBrush(freeDraw.StrokeColor),
                        StrokeThickness = freeDraw.StrokeThickness * _zoomLevel,
                        StrokeLineJoin = PenLineJoin.Round,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round
                    };
                    
                    foreach (var point in freeDraw.Points)
                    {
                        polyline.Points.Add(new Point(point.X * _zoomLevel, point.Y * _zoomLevel));
                    }
                    
                    DrawingCanvas.Children.Add(polyline);
                }
                return;
                
            case TextElement text:
                var textBlock = new TextBlock
                {
                    Text = text.Text,
                    FontSize = text.FontSize * _zoomLevel,
                    FontFamily = new FontFamily(text.FontFamily),
                    FontWeight = text.IsBold ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = new SolidColorBrush(text.StrokeColor)
                };
                Canvas.SetLeft(textBlock, text.Position.X * _zoomLevel);
                Canvas.SetTop(textBlock, text.Position.Y * _zoomLevel);
                DrawingCanvas.Children.Add(textBlock);
                return;
        }
        
        if (shape != null)
        {
            DrawingCanvas.Children.Add(shape);
        }
    }

    private void DrawArrowOnCanvas(ArrowElement arrow)
    {
        var brush = new SolidColorBrush(arrow.StrokeColor);
        var thickness = arrow.StrokeThickness * _zoomLevel;
        
        var start = new Point(arrow.StartPoint.X * _zoomLevel, arrow.StartPoint.Y * _zoomLevel);
        var end = new Point(arrow.EndPoint.X * _zoomLevel, arrow.EndPoint.Y * _zoomLevel);
        var direction = end - start;
        if (direction.Length <= 0) return;
        direction.Normalize();
        
        var headLength = Math.Max(20, arrow.StrokeThickness * 6) * _zoomLevel;
        headLength = Math.Min(headLength, (end - start).Length * 0.5);
        var headWidth = Math.Max(16, arrow.StrokeThickness * 4) * _zoomLevel;
        var basePoint = end - direction * headLength;
        var perp = new Vector(-direction.Y, direction.X);
        perp.Normalize();
        var halfWidth = headWidth / 2;
        var left = basePoint + perp * halfWidth;
        var right = basePoint - perp * halfWidth;
        
        var line = new Line
        {
            X1 = start.X,
            Y1 = start.Y,
            X2 = basePoint.X,
            Y2 = basePoint.Y,
            Stroke = brush,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        DrawingCanvas.Children.Add(line);

        var figure = new PathFigure { StartPoint = end, IsClosed = true, IsFilled = true };
        figure.Segments.Add(new LineSegment(left, true));
        figure.Segments.Add(new LineSegment(right, true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        var path = new Path
        {
            Data = geometry,
            Fill = brush,
            StrokeThickness = 0
        };
        DrawingCanvas.Children.Add(path);
    }

    #endregion

    #region Text Input

    private void ShowTextInput(Point position)
    {
        _isDrawing = false;
        TextInputCanvas.Visibility = Visibility.Visible;
        Canvas.SetLeft(TextInputBorder, position.X);
        Canvas.SetTop(TextInputBorder, position.Y);
        
        TextInputBox.Text = "";
        TextInputBox.FontSize = _fontSize * _zoomLevel;
        TextInputBox.Foreground = new SolidColorBrush(_currentColor);
        
        // Use Dispatcher to ensure focus happens after layout
        Dispatcher.BeginInvoke(new Action(() =>
        {
            TextInputBox.Focus();
            TextInputBox.SelectAll();
        }), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void TextInputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift)
        {
            CommitTextInput();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CancelTextInput();
            e.Handled = true;
        }
    }

    private void TextInputBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (TextInputCanvas.Visibility == Visibility.Visible)
        {
            if (!string.IsNullOrWhiteSpace(TextInputBox.Text))
            {
                CommitTextInput();
            }
            else
            {
                CancelTextInput();
            }
        }
    }

    private void CommitTextInput()
    {
        if (!string.IsNullOrWhiteSpace(TextInputBox.Text))
        {
            SaveUndoState();
            
            var position = new Point(
                Canvas.GetLeft(TextInputBorder) / _zoomLevel,
                Canvas.GetTop(TextInputBorder) / _zoomLevel);
            
            var textElement = new TextElement
            {
                Position = position,
                Text = TextInputBox.Text,
                FontSize = _fontSize,
                StrokeColor = _currentColor
            };
            
            _elements.Add(textElement);
            _redoStack.Clear();
            RedrawElements();
        }
        
        CancelTextInput();
    }

    private void CancelTextInput()
    {
        TextInputCanvas.Visibility = Visibility.Collapsed;
        TextInputBox.Text = "";
        _isDrawing = false;
    }

    #endregion

    #region Undo/Redo

    private void SaveUndoState()
    {
        var snapshot = _elements.Select(e => e.Clone()).ToList();
        _undoStack.Push(snapshot);
        if (_undoStack.Count > 50)
        {
            // Limit undo history
            var temp = _undoStack.ToList();
            temp.RemoveAt(temp.Count - 1);
            _undoStack.Clear();
            foreach (var item in temp.AsEnumerable().Reverse())
            {
                _undoStack.Push(item);
            }
        }
    }

    private void Undo()
    {
        if (_undoStack.Count > 0)
        {
            _redoStack.Push(_elements.Select(e => e.Clone()).ToList());
            var previousState = _undoStack.Pop();
            _elements.Clear();
            _elements.AddRange(previousState);
            RedrawElements();
            UpdateStatus("Undo");
        }
    }

    private void Redo()
    {
        if (_redoStack.Count > 0)
        {
            _undoStack.Push(_elements.Select(e => e.Clone()).ToList());
            var nextState = _redoStack.Pop();
            _elements.Clear();
            _elements.AddRange(nextState);
            RedrawElements();
            UpdateStatus("Redo");
        }
    }

    private void HandleSelectionMouseDown(Point canvasPoint)
    {
        var element = HitTestElements(canvasPoint);
        SelectElement(element);

        if (_selectedElement != null)
        {
            _isDraggingSelection = true;
            _selectionStateSaved = false;
            _selectionDragOrigin = canvasPoint;
            DrawingCanvas.CaptureMouse();
        }
        else
        {
            _isDraggingSelection = false;
        }
    }

    private void HandleSelectionMouseMove(Point canvasPoint)
    {
        if (_selectedElement == null) return;

        var delta = canvasPoint - _selectionDragOrigin;
        if (Math.Abs(delta.X) < double.Epsilon && Math.Abs(delta.Y) < double.Epsilon)
        {
            return;
        }

        if (!_selectionStateSaved)
        {
            SaveUndoState();
            _selectionStateSaved = true;
        }

        var imageDelta = new Vector(delta.X / _zoomLevel, delta.Y / _zoomLevel);
        MoveElement(_selectedElement, imageDelta);
        _selectionDragOrigin = canvasPoint;
        RedrawElements();
    }

    private DrawingElement? HitTestElements(Point canvasPoint)
    {
        var imagePoint = new Point(canvasPoint.X / _zoomLevel, canvasPoint.Y / _zoomLevel);
        for (int i = _elements.Count - 1; i >= 0; i--)
        {
            var element = _elements[i];
            if (IsHit(element, imagePoint))
            {
                return element;
            }
        }
        return null;
    }

    private bool IsHit(DrawingElement element, Point imagePoint)
    {
        switch (element)
        {
            case RectangleElement rect:
                return rect.Bounds.Contains(imagePoint);
            case EllipseElement ellipse:
                var cx = ellipse.Center.X;
                var cy = ellipse.Center.Y;
                var rx = ellipse.RadiusX;
                var ry = ellipse.RadiusY;
                if (rx <= 0 || ry <= 0) return false;
                var dx = (imagePoint.X - cx) / rx;
                var dy = (imagePoint.Y - cy) / ry;
                return dx * dx + dy * dy <= 1.1;
            case LineElement line:
                return IsPointNearLine(imagePoint, line.StartPoint, line.EndPoint, element.StrokeThickness + 2);
            case ArrowElement arrow:
                return IsPointNearLine(imagePoint, arrow.StartPoint, arrow.EndPoint, element.StrokeThickness + 4);
            case FreeDrawElement freeDraw:
                return IsPointNearPolyline(imagePoint, freeDraw.Points, element.StrokeThickness + 3);
            case TextElement text:
                return text.GetBounds().Contains(imagePoint);
            default:
                return false;
        }
    }

    private static bool IsPointNearLine(Point point, Point start, Point end, double tolerance)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        if (Math.Abs(dx) < double.Epsilon && Math.Abs(dy) < double.Epsilon)
        {
            return (point - start).Length <= tolerance;
        }

        var t = ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / (dx * dx + dy * dy);
        t = Math.Max(0, Math.Min(1, t));
        var projection = new Point(start.X + t * dx, start.Y + t * dy);
        return (point - projection).Length <= tolerance;
    }

    private static bool IsPointNearPolyline(Point point, IList<Point> points, double tolerance)
    {
        if (points.Count < 2) return false;
        for (int i = 1; i < points.Count; i++)
        {
            if (IsPointNearLine(point, points[i - 1], points[i], tolerance))
            {
                return true;
            }
        }
        return false;
    }

    private void MoveElement(DrawingElement element, Vector delta)
    {
        switch (element)
        {
            case RectangleElement rect:
                rect.Bounds = new Rect(rect.Bounds.X + delta.X, rect.Bounds.Y + delta.Y, rect.Bounds.Width, rect.Bounds.Height);
                break;
            case EllipseElement ellipse:
                ellipse.Center = new Point(ellipse.Center.X + delta.X, ellipse.Center.Y + delta.Y);
                break;
            case LineElement line:
                line.StartPoint = new Point(line.StartPoint.X + delta.X, line.StartPoint.Y + delta.Y);
                line.EndPoint = new Point(line.EndPoint.X + delta.X, line.EndPoint.Y + delta.Y);
                break;
            case ArrowElement arrow:
                arrow.StartPoint = new Point(arrow.StartPoint.X + delta.X, arrow.StartPoint.Y + delta.Y);
                arrow.EndPoint = new Point(arrow.EndPoint.X + delta.X, arrow.EndPoint.Y + delta.Y);
                break;
            case FreeDrawElement freeDraw:
                for (int i = 0; i < freeDraw.Points.Count; i++)
                {
                    var p = freeDraw.Points[i];
                    freeDraw.Points[i] = new Point(p.X + delta.X, p.Y + delta.Y);
                }
                break;
            case TextElement text:
                text.Position = new Point(text.Position.X + delta.X, text.Position.Y + delta.Y);
                break;
        }

        UpdateSelectionVisual();
    }

    private void SelectElement(DrawingElement? element)
    {
        _selectedElement = element;
        UpdateSelectionVisual();
    }

    private void UpdateSelectionVisual()
    {
        if (_selectedElement == null)
        {
            SelectionOutline.Visibility = Visibility.Collapsed;
            return;
        }

        var bounds = _selectedElement.GetBounds();
        if (bounds.IsEmpty)
        {
            SelectionOutline.Visibility = Visibility.Collapsed;
            return;
        }

        SelectionOutline.Visibility = Visibility.Visible;
        SelectionOutline.Width = bounds.Width * _zoomLevel;
        SelectionOutline.Height = bounds.Height * _zoomLevel;
        Canvas.SetLeft(SelectionOutline, bounds.X * _zoomLevel);
        Canvas.SetTop(SelectionOutline, bounds.Y * _zoomLevel);
    }

    private void BtnUndo_Click(object sender, RoutedEventArgs e) => Undo();
    private void BtnRedo_Click(object sender, RoutedEventArgs e) => Redo();

    private void BtnReset_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show("Reset to original image? All edits will be lost.", 
            "Reset", MessageBoxButton.YesNo, MessageBoxImage.Question);
        
        if (result == MessageBoxResult.Yes)
        {
            _currentImage = _originalImage;
            MainImage.Source = _currentImage;
            _elements.Clear();
            _undoStack.Clear();
            _redoStack.Clear();
            UpdateImageSize();
            RedrawElements();
            UpdateStatus("Reset to original");
        }
    }

    #endregion

    #region Flatten and Export

    private void FlattenDrawings()
    {
        if (_elements.Count == 0) return;
        
        var width = _currentImage.PixelWidth;
        var height = _currentImage.PixelHeight;
        
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(_currentImage, new Rect(0, 0, width, height));
            
            foreach (var element in _elements)
            {
                element.Draw(dc);
            }
        }
        
        var renderBitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        renderBitmap.Render(visual);
        
        _currentImage = renderBitmap;
        _elements.Clear();
    }

    private BitmapSource GetFinalImage()
    {
        if (_elements.Count == 0) return _currentImage;
        
        var width = _currentImage.PixelWidth;
        var height = _currentImage.PixelHeight;
        
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(_currentImage, new Rect(0, 0, width, height));
            
            foreach (var element in _elements)
            {
                element.Draw(dc);
            }
        }
        
        var renderBitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        renderBitmap.Render(visual);
        
        return renderBitmap;
    }

    private WriteableBitmap ConvertToWriteableBitmap(BitmapSource source)
    {
        var wb = new WriteableBitmap(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Pbgra32, null);
        var stride = source.PixelWidth * 4;
        var pixels = new byte[stride * source.PixelHeight];
        source.CopyPixels(pixels, stride, 0);
        wb.WritePixels(new Int32Rect(0, 0, source.PixelWidth, source.PixelHeight), pixels, stride, 0);
        return wb;
    }

    #endregion

    #region Dialog Buttons

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        ImageEdited = false;
        EditedImage = null;
        DialogResult = false;
        Close();
    }

    private void BtnApply_Click(object sender, RoutedEventArgs e)
    {
        EditedImage = GetFinalImage();
        ImageEdited = true;
        DialogResult = true;
        Close();
    }

    #endregion
}
