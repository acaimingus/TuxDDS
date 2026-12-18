using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Microsoft.Extensions.Logging;
using TuxDdsGui.Controllers;
using TuxDDSLib.Dds;
using TuxDdsLib.Export;
using TuxDdsLib.Logging;

namespace TuxDdsGui.Views;

/// <summary>
/// Code-behind for the main window view.
/// </summary>
public partial class MainWindow : Window
{
    private const double MinZoom = 0.1;
    private const double MaxZoom = 50.0;

    /// <summary>
    /// Controller for this view class
    /// </summary>
    private readonly MainWindowController _mainWindowController;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<MainWindowController> _logger;

    private readonly ScaleTransform _imgScaleTransform = new(1.0, 1.0);
    private readonly TranslateTransform _imgTranslateTransform = new(0, 0);
    private readonly IBrush _checkerboardBrush;
    private readonly IBrush _darkCanvasBrush = new SolidColorBrush(Color.Parse("#181B16"));
    private readonly IBrush _lightCanvasBrush = new SolidColorBrush(Color.Parse("#E6EAE1"));

    private double _zoomFactor = 1.0;
    private Vector _panPosition = new(0, 0);
    private Point _lastPointerPosition;
    private bool _isPanning;

    /// <summary>
    /// Constructor
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();

        _checkerboardBrush = CreateCheckerboardBrush();
        ImgBorder.Background = _checkerboardBrush;

        var transformGroup = new TransformGroup();
        transformGroup.Children.Add(_imgScaleTransform);
        transformGroup.Children.Add(_imgTranslateTransform);
        ImgBorder.RenderTransform = transformGroup;

        // Register drag-and-drop handlers for dropping .dds files anywhere on the window
        AddHandler(DragDrop.DragOverEvent, OnWindowDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnWindowDragLeave);
        AddHandler(DragDrop.DropEvent, OnWindowDrop);

        // Create the logger
        _loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddProvider(new TuxLoggerProvider(UpdateApplicationStatus));
        });
        _logger = _loggerFactory.CreateLogger<MainWindowController>();

        // Set the controller for this view and give it a logger
        _mainWindowController = new MainWindowController(this, _logger);

        // Log the first message
        _logger.LogInformation("Welcome to TuxDDS!");
    }

    private static DrawingBrush CreateCheckerboardBrush()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing
        {
            Brush = new SolidColorBrush(Color.Parse("#C4CABF")),
            Geometry = Geometry.Parse("M 0,0 L 20,0 L 20,20 L 0,20 Z")
        });
        group.Children.Add(new GeometryDrawing
        {
            Brush = new SolidColorBrush(Color.Parse("#949C8D")),
            Geometry = Geometry.Parse("M 0,0 L 10,0 L 10,10 L 0,10 Z")
        });
        group.Children.Add(new GeometryDrawing
        {
            Brush = new SolidColorBrush(Color.Parse("#949C8D")),
            Geometry = Geometry.Parse("M 10,10 L 20,10 L 20,20 L 10,20 Z")
        });

        return new DrawingBrush
        {
            TileMode = TileMode.Tile,
            DestinationRect = new RelativeRect(0, 0, 20, 20, RelativeUnit.Absolute),
            Drawing = group
        };
    }

    /// <summary>
    /// Callback method for setting the window title, used for displaying the currently open image in the title bar
    /// </summary>
    /// <param name="title">Title to set for the window</param>
    internal void SetWindowTitle(string title)
    {
        Title = $"TuxDDS - {title}";
    }

    /// <summary>
    /// Callback method for setting status messages from the controller.
    /// </summary>
    /// <param name="message">Status message to be displayed</param>
    internal void UpdateApplicationStatus(string message)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => SbApplicationStatus.Text = message);
    }

    /// <summary>
    /// Callback method for displaying the image from the controller.
    /// </summary>
    /// <param name="writeableBitmap">Bitmap to be displayed</param>
    internal void DisplayDdsImage(WriteableBitmap writeableBitmap)
    {
        ImgDdsTexture.Source = writeableBitmap;
        ResetZoomAndScroll();
        ToggleNoImage(false);

        // Fallback dimensions readout when called directly without full DdsTexture metadata
        if (_mainWindowController.LoadedTexture == null)
        {
            TbMetaDimensions.Text = $"{writeableBitmap.PixelSize.Width} x {writeableBitmap.PixelSize.Height} px";
        }
    }

    /// <summary>
    /// Updates the multi-pane status bar with metadata from the loaded DDS texture.
    /// </summary>
    internal void UpdateTextureMetadata(DdsTexture texture)
    {
        TbMetaFormat.Text = texture.ImageFormat;
        TbMetaDimensions.Text = $"{texture.Width} x {texture.Height} px";
        TbMetaDepth.Text = $"{texture.BitsPerPixel} bpp / {texture.BitsPerColor} bpc";
    }

    /// <summary>
    /// Loads a DDS texture directly from a local file path (used by drag-and-drop, startup arguments, and tests).
    /// </summary>
    internal bool LoadDdsFromPath(string filePath)
    {
        return _mainWindowController.LoadDdsFile(filePath, DisplayDdsImage, SetWindowTitle, UpdateTextureMetadata);
    }

    /// <summary>
    /// Inspects startup CLI arguments (e.g. from OS "Open with..." or freedesktop .desktop %f/%u)
    /// and loads the first file argument if present.
    /// </summary>
    internal bool TryLoadInitialFileFromArgs(string[] args)
    {
        var candidate = args.FirstOrDefault(arg => !string.IsNullOrWhiteSpace(arg));
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        var resolvedPath = Uri.TryCreate(candidate, UriKind.Absolute, out var uri) && uri.IsFile
            ? uri.LocalPath
            : candidate;

        return LoadDdsFromPath(resolvedPath);
    }

    /// <summary>
    /// Helper method for managing if an image is present or not
    /// </summary>
    /// <param name="toggle">Is there currently no image?</param>
    private void ToggleNoImage(bool toggle)
    {
        NoImagePanel.IsVisible = toggle;
        LblNoImage.IsVisible = toggle;

        var hasImage = !toggle;
        ImgBorder.IsVisible = hasImage;
        ZoomFactorBadge.IsVisible = hasImage;
        TbZoomFactor.IsVisible = hasImage;
        ControlHintBadge.IsVisible = hasImage;
        TbControlHint.IsVisible = hasImage;

        BtnExportPng.IsEnabled = hasImage;
        BtnExportJpg.IsEnabled = hasImage;
        BtnZoomIn.IsEnabled = hasImage;
        BtnZoomOut.IsEnabled = hasImage;
        BtnZoomReset.IsEnabled = hasImage;
        BtnZoomFit.IsEnabled = hasImage;

        if (!hasImage)
        {
            TbMetaFormat.Text = "—";
            TbMetaDimensions.Text = "—";
            TbMetaDepth.Text = "—";
            TbMetaZoom.Text = "—";
        }
    }

    private void UpdateZoomText(double zoomValue)
    {
        var truncated = Math.Round(zoomValue, 1, MidpointRounding.ToZero);
        TbZoomFactor.Text = string.Create(CultureInfo.InvariantCulture, $"Zoom: x{truncated:0.0}");
        TbMetaZoom.Text = $"{Math.Round(zoomValue * 100)}%";
    }

    private void ApplyTransform()
    {
        _imgScaleTransform.ScaleX = _zoomFactor;
        _imgScaleTransform.ScaleY = _zoomFactor;
        _imgTranslateTransform.X = _panPosition.X;
        _imgTranslateTransform.Y = _panPosition.Y;
        UpdateZoomText(_zoomFactor);
    }

    private void ZoomByFactor(double factor)
    {
        if (!ImgBorder.IsVisible) return;

        var newZoom = Math.Clamp(_zoomFactor * factor, MinZoom, MaxZoom);
        if (Math.Abs(newZoom - _zoomFactor) < 0.001) return;

        _zoomFactor = newZoom;
        ApplyTransform();
    }

    private void FitImageToViewport()
    {
        if (!ImgBorder.IsVisible || ImgDdsTexture.Source is not Bitmap bitmap) return;

        var viewportWidth = SvPreview.Bounds.Width;
        var viewportHeight = SvPreview.Bounds.Height;
        if (viewportWidth <= 20 || viewportHeight <= 20) return;

        var imgWidth = bitmap.PixelSize.Width;
        var imgHeight = bitmap.PixelSize.Height;
        if (imgWidth <= 0 || imgHeight <= 0) return;

        const double padding = 32.0;
        var scaleX = (viewportWidth - padding) / imgWidth;
        var scaleY = (viewportHeight - padding) / imgHeight;
        var fitZoom = Math.Clamp(Math.Min(scaleX, scaleY), MinZoom, MaxZoom);

        _zoomFactor = fitZoom;
        _panPosition = new Vector(0, 0);
        ApplyTransform();
    }

    /// <summary>
    /// Event handler for zooming via mouse wheel.
    /// </summary>
    private void OnPreviewPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (!ImgBorder.IsVisible) return;

        var zoomDelta = e.Delta.Y > 0 ? 1.15 : (1.0 / 1.15);
        var oldZoom = _zoomFactor;
        var newZoom = Math.Clamp(_zoomFactor * zoomDelta, MinZoom, MaxZoom);

        if (Math.Abs(newZoom - oldZoom) < 0.001) return;

        var mousePos = e.GetPosition(StkWindowContent);
        var scaleRatio = newZoom / oldZoom;

        _panPosition = new Vector(
            mousePos.X - (mousePos.X - _panPosition.X) * scaleRatio,
            mousePos.Y - (mousePos.Y - _panPosition.Y) * scaleRatio
        );

        _zoomFactor = newZoom;
        ApplyTransform();

        e.Handled = true;
    }

    /// <summary>
    /// Event handler for pressing pointer (start drag-pan or middle-click to reset zoom).
    /// </summary>
    private void OnPreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!ImgBorder.IsVisible) return;

        var properties = e.GetCurrentPoint(SvPreview).Properties;

        if (properties.IsMiddleButtonPressed)
        {
            ResetZoomAndScroll();
            e.Handled = true;
            return;
        }

        if (properties.IsLeftButtonPressed)
        {
            _isPanning = true;
            _lastPointerPosition = e.GetPosition(SvPreview);
            e.Pointer.Capture(SvPreview);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Event handler for moving pointer during drag-pan.
    /// </summary>
    private void OnPreviewPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isPanning) return;

        var currentPosition = e.GetPosition(SvPreview);
        var delta = currentPosition - _lastPointerPosition;
        _lastPointerPosition = currentPosition;

        _panPosition = new Vector(
            _panPosition.X + delta.X,
            _panPosition.Y + delta.Y
        );

        _imgTranslateTransform.X = _panPosition.X;
        _imgTranslateTransform.Y = _panPosition.Y;
        e.Handled = true;
    }

    /// <summary>
    /// Event handler for releasing pointer (end drag-pan).
    /// </summary>
    private void OnPreviewPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_isPanning)
        {
            _isPanning = false;
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Resets the zoom level to 100% and pan position to 0,0.
    /// </summary>
    private void ResetZoomAndScroll()
    {
        _zoomFactor = 1.0;
        _panPosition = new Vector(0, 0);
        ApplyTransform();
    }

    /// <summary>
    /// Keyboard shortcuts for fast inspection without leaving the keyboard.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;

        if (e.KeyModifiers == KeyModifiers.Control)
        {
            switch (e.Key)
            {
                case Key.O:
                    OnMiOpenDdsImageClick(this, new RoutedEventArgs());
                    e.Handled = true;
                    break;
                case Key.B:
                    OnMiBatchConvertClick(this, new RoutedEventArgs());
                    e.Handled = true;
                    break;
                case Key.L:
                    OnMiLogClick(this, new RoutedEventArgs());
                    e.Handled = true;
                    break;
                case Key.D0:
                case Key.NumPad0:
                    ResetZoomAndScroll();
                    e.Handled = true;
                    break;
            }
        }
        else if (e.KeyModifiers == KeyModifiers.None)
        {
            switch (e.Key)
            {
                case Key.OemPlus:
                case Key.Add:
                    ZoomByFactor(1.25);
                    e.Handled = true;
                    break;
                case Key.OemMinus:
                case Key.Subtract:
                    ZoomByFactor(1.0 / 1.25);
                    e.Handled = true;
                    break;
                case Key.F:
                    FitImageToViewport();
                    e.Handled = true;
                    break;
                case Key.F1:
                    OnMiAboutClick(this, new RoutedEventArgs());
                    e.Handled = true;
                    break;
            }
        }
    }

    // =========================================================================
    // Drag & Drop Support
    // =========================================================================

    private void OnWindowDragOver(object? sender, DragEventArgs e)
    {
        var files = e.DataTransfer.TryGetFiles();
        var hasFiles = files != null && files.Length > 0;

        if (hasFiles)
        {
            e.DragEffects = DragDropEffects.Copy;
            DropOverlay.IsVisible = true;
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
            DropOverlay.IsVisible = false;
        }

        e.Handled = true;
    }

    private void OnWindowDragLeave(object? sender, DragEventArgs e)
    {
        DropOverlay.IsVisible = false;
    }

    private void OnWindowDrop(object? sender, DragEventArgs e)
    {
        DropOverlay.IsVisible = false;

        try
        {
            var files = e.DataTransfer.TryGetFiles();
            var localPaths = files?
                .Select(item => item.TryGetLocalPath())
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Cast<string>()
                .ToList();

            if (localPaths == null || localPaths.Count == 0)
            {
                return;
            }

            // Prefer the first .dds file if multiple files were dropped; otherwise warn on the first path
            var targetPath = localPaths.FirstOrDefault(p => p.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
                             ?? localPaths[0];

            LoadDdsFromPath(targetPath);
        }
        catch (Exception exception)
        {
            _logger.LogError("{ExceptionMessage}", exception.Message);
        }
        finally
        {
            e.Handled = true;
        }
    }

    // =========================================================================
    // Menu & Toolbar Handlers
    // =========================================================================

    private async void OnMiOpenDdsImageClick(object? sender, RoutedEventArgs eventArgs)
    {
        try
        {
            await _mainWindowController.OpenDdsImage(DisplayDdsImage, SetWindowTitle, UpdateTextureMetadata);
        }
        catch (Exception exception)
        {
            _logger.LogError("{ExceptionMessage}", exception.Message);
        }
    }

    private async void OnMiExportToPngClick(object? sender, RoutedEventArgs eventArgs)
    {
        try
        {
            await _mainWindowController.ExportImage(ExportFormats.PNG);
        }
        catch (Exception exception)
        {
            _logger.LogError("{ExceptionMessage}", exception.Message);
        }
    }

    private async void OnMiExportToJpgClick(object? sender, RoutedEventArgs eventArgs)
    {
        try
        {
            await _mainWindowController.ExportImage(ExportFormats.JPG);
        }
        catch (Exception exception)
        {
            _logger.LogError("{ExceptionMessage}", exception.Message);
        }
    }

    private void OnMiExitClick(object? sender, RoutedEventArgs eventArgs)
    {
        Close();
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e) => ZoomByFactor(1.25);

    private void OnZoomOutClick(object? sender, RoutedEventArgs e) => ZoomByFactor(1.0 / 1.25);

    private void OnZoomResetClick(object? sender, RoutedEventArgs e) => ResetZoomAndScroll();

    private void OnZoomFitClick(object? sender, RoutedEventArgs e) => FitImageToViewport();

    private void SetPreviewBackground(IBrush brush, bool isChecker, bool isDark, bool isLight)
    {
        ImgBorder.Background = brush;
        TgBgChecker.IsChecked = isChecker;
        TgBgDark.IsChecked = isDark;
        TgBgLight.IsChecked = isLight;
    }

    private void OnBgCheckerClick(object? sender, RoutedEventArgs e)
        => SetPreviewBackground(_checkerboardBrush, true, false, false);

    private void OnBgDarkClick(object? sender, RoutedEventArgs e)
        => SetPreviewBackground(_darkCanvasBrush, false, true, false);

    private void OnBgLightClick(object? sender, RoutedEventArgs e)
        => SetPreviewBackground(_lightCanvasBrush, false, false, true);

    private void OnPixelatedToggleClick(object? sender, RoutedEventArgs e)
    {
        var mode = TgPixelated.IsChecked == true
            ? BitmapInterpolationMode.None
            : BitmapInterpolationMode.HighQuality;
        RenderOptions.SetBitmapInterpolationMode(ImgDdsTexture, mode);
        ImgDdsTexture.InvalidateVisual();
    }

    private async void OnMiBatchConvertClick(object? sender, RoutedEventArgs eventArgs)
    {
        try
        {
            var wizardLogger = _loggerFactory.CreateLogger<BatchConvertWizardWindow>();
            var batchConvertWizardWindow = new BatchConvertWizardWindow(wizardLogger);
            await batchConvertWizardWindow.ShowDialog(this);
        }
        catch (Exception exception)
        {
            _logger.LogError("{ExceptionMessage}", exception.Message);
        }
    }

    private void OnMiLogClick(object? sender, RoutedEventArgs e)
    {
        var logWindow = new LogWindow();
        logWindow.Show(this);
    }

    private async void OnMiAboutClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var aboutWindow = new AboutWindow();
            await aboutWindow.ShowDialog(this);
        }
        catch (Exception exception)
        {
            _logger.LogError("{ExceptionMessage}", exception.Message);
        }
    }
}
