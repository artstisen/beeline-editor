namespace Beeline;

internal static class DialogText
{
    // Application information
    internal const string ApplicationName = "Beeline";
    internal const string ApplicationCopyright = "Copyright (c) 2022-2026 Lars Brandt Stisen";
    internal const string ApplicationBy = "by Lars Brandt Stisen (c) 2022-2026";
    internal const string ApplicationVersion = "v0.4.7"; // For display: the same as Version in Beeline.csproj


    internal static string CaptionsSettings => Lang.T("Settings");
    internal static string DeleteFile => Lang.T("Delete file");

    // The buffer (see Buffers): the caption of its questions, and what to do when there is none
    internal static string CaptionBuffer => Lang.T("Buffer");
    internal static string NoBuffer => Lang.T("No buffer: buffer new makes one, buffer notes.md reads a file into it");
    internal static string NotAvailable => Lang.T("N/A");
    internal static string ResetSettingsQuestion => Lang.T("Revert to default settings?");

    // Log
    internal const string InitInitializing = "Initializing...";
    internal const string InitCompleted = "Initialization complete.";
    internal const string InitSetDefaults = "Set default values...";
    internal const string InitDirectoryCheck = "File directory check...";
    internal const string InitOk = "[OK]";
    internal const string InitFailed = "[FAILED]";
    internal const string InitLoadingSettings = "Loading settings...";
    internal const string InitLoadingSettingsError = "Unable to interpret " + FileIo.SettingsFileName;
    internal const string InitDirectoryCheckError = "Directory check failed: ";

    internal const string DirectoryCreated = "Directory created";
    internal const string DefaultSettings = "Default settings";


    internal static string InvalidFileName => Lang.T("Invalid file name");
    // What is wrong with a new name of a file or directory (Tools.FileNameProblem)
    internal static string NameExists => Lang.T("A file or directory with that name already exists");
    internal static string ListNotRead => Lang.T("The list could not be read, so it was not changed");
    internal static string NameControlCharacters => Lang.T("A name cannot contain control characters");
    internal static string NameEnd => Lang.T("A name cannot end with a dot or a space");
    internal static string NameTooLong => Lang.T("A name can be at most 255 characters long");
    internal static string NameCharacter(char c) => Lang.F("A name cannot contain the character {0}", c.ToString());
    internal static string NameReserved(string name) => Lang.F("{0} is reserved by Windows and cannot be used", name);

    internal const string LogShell = "Shell";
    internal const string LogFile = "File: ";
    internal static string DeleteDirectory => Lang.T("Delete directory");
    internal static string DeleteNamed => Lang.T("Delete \"{0}\"?");
    // Deleting to the trash ("trash" in the data directory)
    internal static string TrashNamed => Lang.T("Move \"{0}\" to the trash?");
    internal static string TrashNotPossible => Lang.T("It cannot be moved to the trash");
    internal static string ClipboardAllOff => Lang.T("The clipboard is off (set clipboard true, or set pastebin true)");
    internal static string CopiedToClipboard => Lang.T("Copied to the clipboard");
    internal static string CopiedToPasteBin => Lang.T("Copied to the paste bin");
    internal static string CopiedToBoth => Lang.T("Copied (clipboard, paste bin)");
    internal static string ChoiceYes => Lang.T("Yes");
    internal static string ChoiceNo => Lang.T("No");
    internal static string DeleteFileNote => Lang.T("The file cannot be recovered");
    internal static string DeleteEmptyDirectoryNote => Lang.T("The directory is empty");
    internal static string FileCanceled => Lang.T("Canceled");
    internal static string FileIntoItself => Lang.T("A directory cannot be copied or moved into itself");
    internal static string FileAlreadyThere => Lang.T("It is already in that directory");
    internal static string FileUsedByBeeline => Lang.T("Used by Beeline: it cannot be changed, moved or deleted here");

    internal static string InfoName => Lang.T("Name:");
    internal static string InfoType => Lang.T("Type:");
    internal static string InfoSize => Lang.T("Size:");
    internal static string InfoContent => Lang.T("Content:");
    internal static string InfoCreated => Lang.T("Created:");
    internal static string InfoChanged => Lang.T("Changed:");
    internal static string InfoPath => Lang.T("Path:");
    internal static string InfoTypeDirectory => Lang.T("Directory");
    internal static string InfoTypeNoExtension => Lang.T("File");
    internal static string InfoTypeReadOnly => Lang.T(", read-only");

    internal static string SearchNothing => Lang.T("Write a name or a text to search for");
    internal static string SearchInvalidPattern => Lang.T("Not a regular expression: ");
    internal static string FavoriteMissing => Lang.T("(missing)");
    internal static string FileTooLarge => Lang.T("The file is too large to open (the limit is 10 MB)");
    internal static string FileNotText => Lang.T("This is not a text file");
    internal static string DirectoryNotFound => Lang.T("Directory not found");
    internal static string FileNotFound => Lang.T("File not found");
    internal static string ErrorReadingFile => Lang.T("Error reading file");
    internal static string StatusUnableToSave => Lang.T("Error: Unable to save changes");
    internal static string ErrorFileAlreadyExist => Lang.T("A file with that name is already there");

    internal const string Success = "ok";
    internal const string BTrue = "true";
    internal const string BFalse = "false";

}
