namespace SkyCD.Plugin.Metadata.OpenLibrary.Exceptions;

public sealed class MissingBookMetadataException()
    : MetadataLookupException("Missing book metadata.", null);
