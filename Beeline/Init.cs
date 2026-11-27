namespace Beeline;

/// <summary>
/// What is done when Beeline starts: the data directory checked (and made), the log started in it, and the settings
/// read
/// </summary>
internal static class Init
{
    internal static bool DataDirectoryCreated { get; set; }
    internal static bool UsingDefaultSettings { get; set; }

    /// <summary>
    /// Where a problem is told before the shell runs (the window of Beeline; nowhere until Beeline starts)
    /// </summary>
    internal static TextWriter Errors { get; private set; } = TextWriter.Null;

    internal static void RunInitialization(TextWriter errors)
    {
        Errors = errors;
        DataDirectoryCreated = false;
        UsingDefaultSettings = false;
        Log(DialogText.ApplicationName + " " + DialogText.ApplicationVersion);
        Log(DialogText.InitInitializing);
        Log(DialogText.InitSetDefaults);
        FileOperations.DefaultExtension = FileOperations.MarkdownExtension;
        FileOperations.DeleteToTrash = true;
        // Check default data folder path (writing permissions etc.)
        Log(DialogText.InitDirectoryCheck);
        if (!FileIo.CheckDataDirectory())
        {
            Log(DialogText.InitDirectoryCheckError + FileIo.DirectoryCheckErrorMessage);
            Errors.WriteLine(DialogText.InitDirectoryCheckError + FileIo.DirectoryCheckErrorMessage);
        }
        else
        {
            Log(DataDirectoryCreated ? DialogText.InitOk + " -" + DialogText.DirectoryCreated : DialogText.InitOk);
            // The log is written to log.txt in the data directory from now on (with what is logged so far)
            EventLog.StartFile(Path.Combine(FileIo.GetDataDirectoryName(), EventLog.FileName));
        }

        Log(DialogText.InitLoadingSettings);
        if (!FileIo.LoadSettings())
        {
            Log(DialogText.InitFailed);
            Log(DialogText.InitLoadingSettingsError);
            // The settings file is not written now: when a setting is changed, a copy of it is kept first
            // (settings.ini.bad)
            Log("(using the default settings)");
            Errors.WriteLine(DialogText.InitLoadingSettingsError);
        }
        else if (UsingDefaultSettings)
        {
            Log(DialogText.InitOk + " (" + DialogText.DefaultSettings + ")");
            FileIo.SaveSettings(); // Save a fresh settings file
        }
        else
        {
            Log(DialogText.InitOk);
        }

        Log(DialogText.InitCompleted);
    }

    /// <summary>
    /// Add a line to the log
    /// </summary>
    private static void Log(string text) => EventLog.Add(text);
}
