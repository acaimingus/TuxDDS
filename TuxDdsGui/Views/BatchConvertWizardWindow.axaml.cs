using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TuxDdsGui.Controllers;
using TuxDdsLib.Export;

namespace TuxDdsGui.Views;

public partial class BatchConvertWizardWindow : Window
{
    private readonly BatchConvertWizardController _batchConvertWizardController;
    private readonly ILogger _logger;

    public BatchConvertWizardWindow() : this(NullLogger.Instance)
    {
    }

    public BatchConvertWizardWindow(ILogger logger)
    {
        InitializeComponent();

        _logger = logger;
        _batchConvertWizardController = new BatchConvertWizardController(this);

        CbOutputFormats.ItemsSource = Enum.GetValues<ExportFormats>();
        CbOutputFormats.SelectedIndex = 0;

        CbOutputFormats.SelectionChanged += (_, _) => EvaluatePropertyChanges();
        TbInputFolder.TextChanged += (_, _) => EvaluatePropertyChanges();
        TbOutputFolder.TextChanged += (_, _) => EvaluatePropertyChanges();
        TbAppendName.TextChanged += (_, _) => EvaluatePropertyChanges();
        TbBatchRename.TextChanged += (_, _) => EvaluatePropertyChanges();
        RbKeepName.IsCheckedChanged += (_, _) => EvaluatePropertyChanges();
        RbAppendName.IsCheckedChanged += (_, _) => EvaluatePropertyChanges();
        RbBatchRename.IsCheckedChanged += (_, _) => EvaluatePropertyChanges();

        EvaluatePropertyChanges();
    }

    private void EvaluatePropertyChanges()
    {
        // Check if the convert button is enabled
        BtnConvert.IsEnabled = IsConvertEnabled();

        // Check if naming strategy can be selected
        RbKeepName.IsEnabled = IsNamingEnabled();
        RbAppendName.IsEnabled = IsNamingEnabled();
        TbAppendName.IsEnabled = IsAppendRenameEnabled();
        LblAppendNameHint.IsEnabled = IsAppendRenameEnabled();
        RbBatchRename.IsEnabled = IsNamingEnabled();
        TbBatchRename.IsEnabled = IsBatchRenameEnabled();
        LblBatchRenameHint.IsEnabled = IsBatchRenameEnabled();
        CbOutputFormats.IsEnabled = IsNamingEnabled();

        // Set the hints for the naming strategies
        if (IsNamingEnabled())
        {
            SetAppendHint();
            SetBatchRenameHint();
        }
        else
        {
            LblAppendNameHint.Content = string.Empty;
            LblBatchRenameHint.Content = string.Empty;
        }

        UpdateValidationStatus();
    }

    private void UpdateValidationStatus()
    {
        if (string.IsNullOrWhiteSpace(TbInputFolder.Text) || string.IsNullOrWhiteSpace(TbOutputFolder.Text))
        {
            TbValidationStatus.Text = "Select both an input folder and an output folder.";
            TbValidationStatus.Foreground = GetThemeBrush("ClassicTextMuted", Brushes.Gray);
            return;
        }

        if (!Directory.Exists(TbInputFolder.Text))
        {
            TbValidationStatus.Text = "Input folder does not exist.";
            TbValidationStatus.Foreground = GetThemeBrush("ClassicDanger", Brushes.IndianRed);
            return;
        }

        if (!Directory.Exists(TbOutputFolder.Text))
        {
            TbValidationStatus.Text = "Output folder does not exist.";
            TbValidationStatus.Foreground = GetThemeBrush("ClassicDanger", Brushes.IndianRed);
            return;
        }

        if (RbAppendName.IsChecked == true && string.IsNullOrWhiteSpace(TbAppendName.Text))
        {
            TbValidationStatus.Text = "Enter a suffix to append to converted file names.";
            TbValidationStatus.Foreground = GetThemeBrush("ClassicAccent", Brushes.Gold);
            return;
        }

        if (RbBatchRename.IsChecked == true && string.IsNullOrWhiteSpace(TbBatchRename.Text))
        {
            TbValidationStatus.Text = "Enter a base name for sequential batch renaming.";
            TbValidationStatus.Foreground = GetThemeBrush("ClassicAccent", Brushes.Gold);
            return;
        }

        TbValidationStatus.Text = "Ready to batch convert.";
        TbValidationStatus.Foreground = GetThemeBrush("ClassicSuccess", Brushes.LightGreen);
    }

    private IBrush GetThemeBrush(string key, IBrush fallback)
    {
        if (this.TryFindResource(key, ActualThemeVariant, out var resource) && resource is IBrush brush)
        {
            return brush;
        }

        return fallback;
    }

    private async void BtnSelectInputFolderClicked(object? sender, RoutedEventArgs e)
    {
        try
        {
            TbInputFolder.Text =
                await _batchConvertWizardController.PickFolder("Select Folder with DDS files to convert");
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to select input folder");
        }
    }

    private async void BtnSelectOutputFolderClicked(object? sender, RoutedEventArgs e)
    {
        try
        {
            TbOutputFolder.Text = await _batchConvertWizardController.PickFolder("Select Output Folder");
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to select output folder");
        }
    }

    private void BtnCancelClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void BtnConvertClicked(object? sender, RoutedEventArgs e)
    {
        try
        {
            // Get the values of the checkboxes
            var recursive = ChkRecursive.IsChecked == true;
            var keepFolders = ChkKeepFolders.IsChecked == true;

            // Check if the selected output format is a valid enum
            if (CbOutputFormats.SelectedItem is ExportFormats selectedFormat)
            {
                // Check if the paths are not empty
                if (TbInputFolder.Text != null && TbOutputFolder.Text != null)
                {
                    _logger.LogInformation("Starting the batch conversion...");

                    // Determine the selected naming strategy and string
                    var namingStrategy = NamingStrategies.KeepName;
                    string? namingString = null;

                    if (RbBatchRename.IsChecked == true)
                    {
                        namingStrategy = NamingStrategies.BatchRename;
                        namingString = TbBatchRename.Text;
                    }
                    else if (RbAppendName.IsChecked == true)
                    {
                        namingStrategy = NamingStrategies.Append;
                        namingString = TbAppendName.Text;
                    }

                    var options = new BatchExportOptions
                    {
                        InputFolder = TbInputFolder.Text,
                        OutputFolder = TbOutputFolder.Text,
                        OutputFormat = selectedFormat,
                        RecursiveSearch = recursive,
                        KeepFolderStructure = keepFolders,
                        NamingStrategy = namingStrategy,
                        NamingString = namingString
                    };

                    // Start the batch conversion
                    _ = BatchConvertWizardController.BatchConvert(options, _logger);

                    // Close the wizard
                    Close();
                }
                else
                {
                    _logger.LogError("The input/output path was empty.");
                }
            }
            else
            {
                _logger.LogError("The selected output format was invalid.");
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "An error occurred during conversion setup");
        }
    }

    /// <summary>
    /// Quick check whether to enable the convert button; needs input, output and name set
    /// </summary>
    /// <returns>True, if the button should be enabled, else False</returns>
    private bool IsConvertEnabled()
    {
        if (!ValidatePaths()) return false;

        // If the radio button for appending to the file name is checked, make sure there is an input in the box
        if (RbAppendName.IsChecked == true)
        {
            if (string.IsNullOrWhiteSpace(TbAppendName.Text)) return false;
        }

        // If the radio button for batch renaming is enabled, make sure there is an input in the box
        if (RbBatchRename.IsChecked == true)
        {
            if (string.IsNullOrWhiteSpace(TbBatchRename.Text)) return false;
        }

        return true;
    }

    /// <summary>
    /// Quick check if the naming strategies in general should be enabled
    /// </summary>
    /// <returns>True, if valid paths are given, else False</returns>
    private bool IsNamingEnabled()
    {
        return ValidatePaths();
    }

    /// <summary>
    /// Quick check if the needed fields for the append strategy are set/selected
    /// </summary>
    /// <returns>True, if append renaming should be enabled, else False</returns>
    private bool IsAppendRenameEnabled()
    {
        return ValidatePaths() && RbAppendName.IsChecked == true;
    }

    /// <summary>
    /// Quick check if the needed fields for the batch rename strategy are set/selected
    /// </summary>
    /// <returns>True, if batch renaming should be enabled, else False</returns>
    private bool IsBatchRenameEnabled()
    {
        return ValidatePaths() && RbBatchRename.IsChecked == true;
    }

    private string GetNormalizedOutputPrefix()
    {
        var folder = TbOutputFolder.Text ?? string.Empty;
        if (string.IsNullOrEmpty(folder)) return string.Empty;
        return folder.EndsWith(Path.DirectorySeparatorChar) || folder.EndsWith(Path.AltDirectorySeparatorChar)
            ? folder
            : folder + Path.DirectorySeparatorChar;
    }

    private string GetSelectedExtension()
    {
        return CbOutputFormats.SelectedItem is ExportFormats format
            ? format.ToString().ToLowerInvariant()
            : "png";
    }

    /// <summary>
    /// Method for setting the example file path when using the append naming strategy
    /// </summary>
    private void SetAppendHint()
    {
        LblAppendNameHint.Content =
            $"Preview: {GetNormalizedOutputPrefix()}{{FILENAME}}-{TbAppendName.Text}.{GetSelectedExtension()}";
    }

    /// <summary>
    /// Method for setting the example file path when using the batch rename strategy
    /// </summary>
    private void SetBatchRenameHint()
    {
        LblBatchRenameHint.Content =
            $"Preview: {GetNormalizedOutputPrefix()}{TbBatchRename.Text}-1.{GetSelectedExtension()}";
    }

    /// <summary>
    /// Helper method for quick verification, if the user input valid paths into the input and output fields
    /// </summary>
    /// <returns>True, if not empty and a valid path, else False</returns>
    private bool ValidatePaths()
    {
        // Check if the output and input directories are not whitespace or empty
        if (string.IsNullOrWhiteSpace(TbInputFolder.Text) || string.IsNullOrWhiteSpace(TbOutputFolder.Text))
        {
            return false;
        }

        // Check if the output and input directories are existing paths
        if (!Directory.Exists(TbInputFolder.Text) || !Directory.Exists(TbOutputFolder.Text))
        {
            return false;
        }

        // Looks fine
        return true;
    }
}
