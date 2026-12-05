namespace SkyCD.Plugin.Metadata.OpenLibrary.Exceptions;

public sealed class OpenLibraryLocalizationException(string detail)
    : System.InvalidOperationException($"Open Library localization error: {detail}.");
