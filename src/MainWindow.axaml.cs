using System;
using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace MandelbrotAvalonia;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private WriteableBitmap? bitmap;
    private bool isSelecting = false;
    private Point startPoint;
    private Rect selectionRect;
    private bool isPanning = false;
    private Point lastPanPoint;

    private double xMin = -2, xMax = 1, yMin = -1.5, yMax = 1.5;

    public double XMin
    {
        get => xMin;
        set { xMin = value; OnPropertyChanged(nameof(XMin)); }
    }

    public double XMax
    {
        get => xMax;
        set { xMax = value; OnPropertyChanged(nameof(XMax)); }
    }

    public double YMin
    {
        get => yMin;
        set { yMin = value; OnPropertyChanged(nameof(YMin)); }
    }

    public double YMax
    {
        get => yMax;
        set { yMax = value; OnPropertyChanged(nameof(YMax)); }
    }
    
    public new event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        UpdateZoomValueDisplay();
    }

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        
        int coreCount = Environment.ProcessorCount;
        if (ThreadSlider != null)
        {
            ThreadSlider.Maximum = coreCount;
            ThreadSlider.Value = coreCount;
        }
        
        UpdateZoomValueDisplay();
    }

    private void StartButton_Click(object? sender, RoutedEventArgs e)
    {
        xMin = -2; xMax = 1; yMin = -1.5; yMax = 1.5;
        FixAspectRatio(); 
        RenderMandelbrot();
    }

    private void RenderMandelbrot()
    {
        int width = (int)FractalCanvas.Bounds.Width;
        int height = (int)FractalCanvas.Bounds.Height;
        if (width <= 0 || height <= 0) return;

        bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        MandelbrotRenderer renderer = new MandelbrotRenderer();
        Stopwatch stopwatch = Stopwatch.StartNew();

        int iterationCount = 0;
        if (IterationCountSlider != null && IterationCountSlider.Value > 0)
            iterationCount = (int)Math.Pow(10, IterationCountSlider.Value);
        
        int threadCount = ThreadSlider != null ? (int)ThreadSlider.Value : 1;
        renderer.Render(bitmap, XMin, XMax, YMin, YMax, iterationCount, threadCount);
        stopwatch.Stop();
        
        if (IterationCountLabel != null)
            IterationCountLabel.Content = $"Itérations : {renderer.IterationCount}";
            
        if (TimeLabel != null)
            TimeLabel.Content = $"Temps de calcul : {stopwatch.ElapsedMilliseconds} ms";

        FractalCanvas.Background = new ImageBrush(bitmap);
    }

    private void UpdateZoomValueDisplay()
    {
        if (ZoomLevel != null)
            ZoomLevel.Content = $"Zoom : {MandelbrotRenderer.GetZoomFactor(XMin, XMax, YMin, YMax):E2}";
    }

    private void ThreadSlider_ValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (ThreadCountLabel != null) ThreadCountLabel.Content = $"{e.NewValue} threads";
    }

    private void IterationCountSlider_ValueChanged(object? sender, RangeBaseValueChangedEventArgs e) => RenderMandelbrot();

    private async void CopyToClipboard_Click(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard != null) await clipboard.SetTextAsync($"{XMin};{XMax};{YMin};{YMax}");
    }

    private async void PasteFromClipboard_Click(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard == null) return;
        string? text = await clipboard.TryGetTextAsync();
        if (string.IsNullOrEmpty(text)) return;
        string[] parts = text.Split(';');
        if (parts.Length == 4 && double.TryParse(parts[0], out double x1) && double.TryParse(parts[1], out double x2) && 
            double.TryParse(parts[2], out double y1) && double.TryParse(parts[3], out double y2))
        {
            XMin = x1; XMax = x2; YMin = y1; YMax = y2;
            
            // CORRECTION ICI : On recalcule les proportions pour s'adapter à la taille actuelle de la fenêtre
            // Cela empêche l'écrasement de la fractale !
            FixAspectRatio(); 
            
            RenderMandelbrot();
        }
    }

    private void Canvas_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(FractalCanvas);
        if (point.Properties.IsLeftButtonPressed)
        {
            startPoint = point.Position;
            isSelecting = true;
            Canvas.SetLeft(SelectionRectangle, startPoint.X);
            Canvas.SetTop(SelectionRectangle, startPoint.Y);
            SelectionRectangle.Width = 0; SelectionRectangle.Height = 0;
            SelectionRectangle.IsVisible = true;
        }
        else if (point.Properties.IsRightButtonPressed)
        {
            isPanning = true;
            lastPanPoint = point.Position;
        }
    }

    private void Canvas_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (isSelecting)
        {
            Point currentPoint = e.GetPosition(FractalCanvas);
            double x = Math.Min(startPoint.X, currentPoint.X);
            double y = Math.Min(startPoint.Y, currentPoint.Y);
            double w = Math.Abs(currentPoint.X - startPoint.X);
            double h = Math.Abs(currentPoint.Y - startPoint.Y);
            Canvas.SetLeft(SelectionRectangle, x);
            Canvas.SetTop(SelectionRectangle, y);
            SelectionRectangle.Width = w; SelectionRectangle.Height = h;
        }
        else if (isPanning)
        {
            Point currentPoint = e.GetPosition(FractalCanvas);
            double deltaX = currentPoint.X - lastPanPoint.X;
            double deltaY = currentPoint.Y - lastPanPoint.Y;
            double canvasWidth = FractalCanvas.Bounds.Width;
            double canvasHeight = FractalCanvas.Bounds.Height;
            double complexDeltaX = (XMax - XMin) * (deltaX / canvasWidth);
            double complexDeltaY = (YMax - YMin) * (deltaY / canvasHeight);
            XMin -= complexDeltaX; XMax -= complexDeltaX;
            YMin -= complexDeltaY; YMax -= complexDeltaY;
            lastPanPoint = currentPoint;
            RenderMandelbrot();
        }
    }

    private void Canvas_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Left && isSelecting)
        {
            isSelecting = false;
            selectionRect = new Rect(Canvas.GetLeft(SelectionRectangle), Canvas.GetTop(SelectionRectangle), SelectionRectangle.Width, SelectionRectangle.Height);
            double canvasRatio = FractalCanvas.Bounds.Width / FractalCanvas.Bounds.Height;
            if (selectionRect.Width / selectionRect.Height > canvasRatio)
                selectionRect = selectionRect.WithHeight(selectionRect.Width / canvasRatio);
            else
                selectionRect = selectionRect.WithWidth(selectionRect.Height * canvasRatio);
            SelectionRectangle.IsVisible = false;
            ZoomToSelection();
        }
        else if (e.InitialPressMouseButton == MouseButton.Right) isPanning = false;
    }

    private void Canvas_PointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        double w = FractalCanvas.Bounds.Width, h = FractalCanvas.Bounds.Height;
        if (w <= 0 || h <= 0) return;
        Point m = e.GetPosition(FractalCanvas);
        double mCX = XMin + (XMax - XMin) * (m.X / w);
        double mCY = YMin + (YMax - YMin) * (m.Y / h);
        double zoom = e.Delta.Y > 0 ? 0.8 : 1.25;
        double nRX = (XMax - XMin) * zoom, nRY = (YMax - YMin) * zoom;
        XMin = mCX - (m.X / w) * nRX; XMax = XMin + nRX;
        YMin = mCY - (m.Y / h) * nRY; YMax = YMin + nRY;
        RenderMandelbrot();
    }

    private void ZoomToSelection()
    {
        if (selectionRect.Width < 5 || selectionRect.Height < 5) return;
        double w = FractalCanvas.Bounds.Width, h = FractalCanvas.Bounds.Height;
        double nXMin = XMin + (XMax - XMin) * selectionRect.Left / w;
        double nXMax = XMin + (XMax - XMin) * selectionRect.Right / w;
        double nYMin = YMin + (YMax - YMin) * selectionRect.Top / h;
        double nYMax = YMin + (YMax - YMin) * selectionRect.Bottom / h;
        XMin = nXMin; YMin = nYMin; XMax = nXMax; YMax = nYMax;
        RenderMandelbrot();
    }
    
    private void FixAspectRatio()
    {
        double w = FractalCanvas.Bounds.Width, h = FractalCanvas.Bounds.Height;
        if (w <= 0 || h <= 0) return;
        double cR = w / h, cYR = YMax - YMin, cX = (XMax + XMin) / 2.0, nXR = cYR * cR;
        xMin = cX - nXR / 2.0; xMax = cX + nXR / 2.0;
        OnPropertyChanged(nameof(XMin)); OnPropertyChanged(nameof(XMax));
    }

    private void FractalCanvas_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width > 0 && e.NewSize.Height > 0) { FixAspectRatio(); RenderMandelbrot(); }
    }
}