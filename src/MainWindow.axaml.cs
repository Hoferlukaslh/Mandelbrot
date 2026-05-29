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
    
    // Variables pour la sélection (zoom au clic gauche)
    private bool isSelecting = false;
    private Point startPoint;
    private Rect selectionRect;

    // Variables pour le déplacement (pan au clic droit)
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
        UpdateZoomValueDisplay();
    }

    private void StartButton_Click(object? sender, RoutedEventArgs e)
    {
        xMin = -2;
        xMax = 1;
        yMin = -1.5;
        yMax = 1.5;

        RenderMandelbrot();
    }

    private void RenderMandelbrot()
    {
        int width = (int)FractalCanvas.Bounds.Width;
        int height = (int)FractalCanvas.Bounds.Height;

        if (width <= 0 || height <= 0) return;

        bitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Opaque);

        MandelbrotRenderer renderer = new MandelbrotRenderer();

        Stopwatch stopwatch = Stopwatch.StartNew();

        int iterationCount = 0;
        if (IterationCountSlider != null && IterationCountSlider.Value > 0)
        {
            // On transforme la valeur linéaire (ex: 3) en valeur logarithmique (ex: 10^3 = 1000)
            iterationCount = (int)Math.Pow(10, IterationCountSlider.Value);
        }
        int threadCount = ThreadSlider != null ? (int)ThreadSlider.Value : 1;
        
        renderer.Render(bitmap, XMin, XMax, YMin, YMax, iterationCount, threadCount);

        stopwatch.Stop();
        
        if (IterationCountLabel != null)
            IterationCountLabel.Content = $"Nombre d'itérations : {renderer.IterationCount}";
            
        if (TimeLabel != null)
            TimeLabel.Content = $"Temps de calcul : {stopwatch.ElapsedMilliseconds} ms";

        FractalCanvas.Background = new ImageBrush(bitmap);
    }

    private void UpdateZoomValueDisplay()
    {
        if (ZoomLevel != null)
        {
            ZoomLevel.Content = $"Zoom : {MandelbrotRenderer.GetZoomFactor(XMin, XMax, YMin, YMax)}";
        }
    }

    private void ThreadSlider_ValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (ThreadCountLabel != null)
        {
            ThreadCountLabel.Content = $"{e.NewValue} threads";
        }
    }

    private void IterationCountSlider_ValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        RenderMandelbrot();
    }

    private async void CopyToClipboard_Click(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard != null)
        {
            string clipboardText = $"{XMin};{XMax};{YMin};{YMax}";
            await clipboard.SetTextAsync(clipboardText);
            Debug.WriteLine("Coordonnées copiées dans le presse-papiers");
        }
    }

    private async void PasteFromClipboard_Click(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard != null)
        {
            try
            {
                string? clipboardText = await clipboard.TryGetTextAsync();
                
                if (!string.IsNullOrEmpty(clipboardText))
                {
                    string[] parts = clipboardText.Split(';');

                    if (parts.Length == 4 &&
                        double.TryParse(parts[0], out double newXMin) &&
                        double.TryParse(parts[1], out double newXMax) &&
                        double.TryParse(parts[2], out double newYMin) &&
                        double.TryParse(parts[3], out double newYMax))
                    {
                        XMin = newXMin;
                        XMax = newXMax;
                        YMin = newYMin;
                        YMax = newYMax;
                        RenderMandelbrot();
                    }
                    else
                    {
                        Debug.WriteLine("Le contenu du presse-papiers est invalide");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Impossible d'accéder au presse-papiers: {ex.Message}");
            }
        }
    }

    private void Canvas_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(FractalCanvas);

        if (point.Properties.IsLeftButtonPressed)
        {
            // Début de la sélection (Zoom)
            startPoint = point.Position;
            isSelecting = true;

            Canvas.SetLeft(SelectionRectangle, startPoint.X);
            Canvas.SetTop(SelectionRectangle, startPoint.Y);
            SelectionRectangle.Width = 0;
            SelectionRectangle.Height = 0;

            SelectionRectangle.IsVisible = true;
        }
        else if (point.Properties.IsRightButtonPressed)
        {
            // Début du déplacement (Pan)
            isPanning = true;
            lastPanPoint = point.Position;
        }
    }

    private void Canvas_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (isSelecting)
        {
            // Mise à jour du rectangle de sélection
            Point currentPoint = e.GetPosition(FractalCanvas);

            double x = Math.Min(startPoint.X, currentPoint.X);
            double y = Math.Min(startPoint.Y, currentPoint.Y);
            double width = Math.Abs(currentPoint.X - startPoint.X);
            double height = Math.Abs(currentPoint.Y - startPoint.Y);

            Canvas.SetLeft(SelectionRectangle, x);
            Canvas.SetTop(SelectionRectangle, y);
            SelectionRectangle.Width = width;
            SelectionRectangle.Height = height;
        }
        else if (isPanning)
        {
            // Mise à jour du déplacement de la fractale
            Point currentPoint = e.GetPosition(FractalCanvas);
            
            double deltaX = currentPoint.X - lastPanPoint.X;
            double deltaY = currentPoint.Y - lastPanPoint.Y;

            double canvasWidth = FractalCanvas.Bounds.Width;
            double canvasHeight = FractalCanvas.Bounds.Height;

            // Conversion des pixels de l'écran en unités du plan complexe
            double complexDeltaX = (XMax - XMin) * (deltaX / canvasWidth);
            double complexDeltaY = (YMax - YMin) * (deltaY / canvasHeight);

            // On soustrait car déplacer la souris vers la droite correspond à bouger la "caméra" vers la gauche
            XMin -= complexDeltaX;
            XMax -= complexDeltaX;
            YMin -= complexDeltaY;
            YMax -= complexDeltaY;

            lastPanPoint = currentPoint;
            
            // Rendu en temps réel pendant le déplacement
            RenderMandelbrot();
        }
    }

    private void Canvas_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Left && isSelecting)
        {
            // Fin de la sélection et application du zoom
            isSelecting = false;

            selectionRect = new Rect(
                Canvas.GetLeft(SelectionRectangle),
                Canvas.GetTop(SelectionRectangle),
                SelectionRectangle.Width,
                SelectionRectangle.Height);

            double canvasRatio = FractalCanvas.Bounds.Width / FractalCanvas.Bounds.Height;
            double rectRatio = selectionRect.Width / selectionRect.Height;

            if (rectRatio > canvasRatio)
            {
                selectionRect = selectionRect.WithHeight(selectionRect.Width / canvasRatio);
            }
            else
            {
                selectionRect = selectionRect.WithWidth(selectionRect.Height * canvasRatio);
            }

            SelectionRectangle.IsVisible = false;

            ZoomToSelection();
        }
        else if (e.InitialPressMouseButton == MouseButton.Right && isPanning)
        {
            // Fin du déplacement
            isPanning = false;
        }
    }

    private void ZoomToSelection()
    {
        if (selectionRect.Width < 5 || selectionRect.Height < 5) return;

        double canvasWidth = FractalCanvas.Bounds.Width;
        double canvasHeight = FractalCanvas.Bounds.Height;

        double newXMin = XMin + (XMax - XMin) * selectionRect.Left / canvasWidth;
        double newXMax = XMin + (XMax - XMin) * selectionRect.Right / canvasWidth;
        double newYMin = YMin + (YMax - YMin) * selectionRect.Top / canvasHeight;
        double newYMax = YMin + (YMax - YMin) * selectionRect.Bottom / canvasHeight;

        XMin = newXMin;
        YMin = newYMin;
        XMax = newXMax;
        YMax = newYMax;

        RenderMandelbrot();
    }
}