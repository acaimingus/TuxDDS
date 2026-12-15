using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Microsoft.Extensions.Logging;
using TuxDdsGui.Views;
using TuxDDSLib.Dds;
using TuxDdsLib.Export;

namespace TuxDdsGui.Controllers;

/// <summary>
/// Controller class for the main window view.
/// </summary>
public class MainWindowController
{
    private DdsTexture? _loadedDdsImageTexture;
    private readonly MainWindow _mainWindow;
    private readonly ILogger<MainWindowController> _logger;

    public MainWindowController(MainWindow mainWindow, ILogger<MainWindowController> logger)
    {
        _mainWindow = mainWindow;
        _logger = logger;
    }

    /// <summary>
    /// Gets the currently loaded DDS texture, if any.
    /// </summary>
    public DdsTexture? LoadedTexture => _loadedDdsImageTexture;

    /// <summary>
    /// Method for handling the request to open a DDS image texture via file picker.
    /// </summary>
    /// <param name="displayCallback">Display callback to hand over the image to display to the UI</param>
    /// <param name="titleCallback">Title callback to set the window title to the loaded image path</param>
    /// <param name="metadataCallback">Optional callback to update texture metadata displays</param>
    public async Task OpenDdsImage(
        Action<WriteableBitmap> displayCallback,
        Action<string> titleCallback,
        Action<DdsTexture>? metadataCallback = null)
    {
        // Create a file chooser dialog
        var topLevel = TopLevel.GetTopLevel(_mainWindow);
        var files = await topLevel!.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "TuxDDS - Load a DDS image texture",
            SuggestedStartLocation = await topLevel.StorageProvider.TryGetWellKnownFolderAsync(WellKnownFolder.Desktop),
            AllowMultiple = false,
            FileTypeFilter =
            [
                // Filter for DDS images with a fallback to all files
                new FilePickerFileType("DDS Image")
                {
                    Patterns = ["*.dds", "*.DDS"]
                },
                FilePickerFileTypes.All
            ]
        });

        if (files.Count >= 1)
        {
            // Get the selected file
            var selectedFile = files[0].TryGetLocalPath();
            if (selectedFile == null)
            {
                _logger.LogInformation("No DDS image selected.");
                return;
            }

            LoadDdsFile(selectedFile, displayCallback, titleCallback, metadataCallback);
        }
    }

    /// <summary>
    /// Loads a DDS texture directly from a local file path (used by both the file picker and drag-and-drop).
    /// </summary>
    public bool LoadDdsFile(
        string selectedFile,
        Action<WriteableBitmap> displayCallback,
        Action<string> titleCallback,
        Action<DdsTexture>? metadataCallback = null)
    {
        // Safety check if there is a selected DDS file
        if (string.IsNullOrWhiteSpace(selectedFile) ||
            !selectedFile.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Unsupported file '{FilePath}'. Please select or drop a .dds image.", selectedFile);
            return false;
        }

        // Load the specified image texture
        var loadedTexture = DdsLoader.LoadDdsTexture(selectedFile, _logger);
        if (loadedTexture == null)
        {
            return false;
        }

        _loadedDdsImageTexture = loadedTexture;

        // Create a WriteableBitmap for the DDS texture
        var writeableBitmap = new WriteableBitmap(
            new PixelSize(_loadedDdsImageTexture.Width, _loadedDdsImageTexture.Height),
            new Vector(96, 96),
            PixelFormat.Rgba8888,
            AlphaFormat.Unpremul);

        using (var lockedFrameBuffer = writeableBitmap.Lock())
        {
            Marshal.Copy(_loadedDdsImageTexture.PreviewImageData, 0, lockedFrameBuffer.Address,
                _loadedDdsImageTexture.PreviewImageData.Length);
        }

        // Use the display callback to display the image
        displayCallback(writeableBitmap);

        // Use the title callback to change the window title
        titleCallback(_loadedDdsImageTexture.FileName);

        // Notify metadata observers
        metadataCallback?.Invoke(_loadedDdsImageTexture);
        return true;
    }
    
    /// <summary>
    /// Method for handling an export request from the UI.
    /// </summary>
    /// <param name="exportFormat">The requested format for the export</param>
    public async Task ExportImage(ExportFormats exportFormat)
    {
        // Return if there is no loaded DDS texture
        if (_loadedDdsImageTexture == null)
        {
            _logger.LogInformation("No image to export.");
            return;
        }

        // Create the needed extension format
        var extension = $".{exportFormat.ToString().ToLower()}";
        
        // Create a file saver dialog and get the path to save the file
        var topLevel = TopLevel.GetTopLevel(_mainWindow);
        var file = await topLevel?.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = $"TuxDDS - Export to {exportFormat}",
            SuggestedStartLocation = await topLevel.StorageProvider.TryGetWellKnownFolderAsync(WellKnownFolder.Desktop),
            SuggestedFileName = System.IO.Path.GetFileNameWithoutExtension(_loadedDdsImageTexture.FileName),
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices =
            [
                new FilePickerFileType($"{exportFormat} Image")
                {
                    Patterns = [$"*{extension}"]
                }
            ]
        })!;

        var localFilePath = file?.TryGetLocalPath();

        if (localFilePath != null)
        {
            if (!localFilePath.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                localFilePath += extension;
            }

            switch (exportFormat)
            {
                case ExportFormats.PNG:
                    Exporter.ExportToPng(localFilePath, _loadedDdsImageTexture.PreviewImageData,
                        _loadedDdsImageTexture.Width, _loadedDdsImageTexture.Height, _logger);
                    break;
                case ExportFormats.JPG:
                    Exporter.ExportToJpg(localFilePath, _loadedDdsImageTexture.PreviewImageData,
                        _loadedDdsImageTexture.Width, _loadedDdsImageTexture.Height, _logger);
                    break;
                default:
                    _logger.LogError("Selected invalid export format: {ExportFormat}", exportFormat.ToString());
                    return;
            }
        }
    }
}